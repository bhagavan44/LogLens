#!/usr/bin/env python3
"""Measures a published LogLens for Linux against the performance budgets of SPEC.md section 4 (NFR-1 ... NFR-7).

The app is started with --data-dir in an empty scratch folder on synthetic Serilog logs the script writes itself, so neither your profile nor
any log of yours is touched. It needs an X display (a window manager is not needed) and libX11 and libXtst; the script drives the window with
the keyboard and pointer of that display and reads its pixels, so give it a display of its own:

    dotnet cake build/publish.cake --runtime=linux-x64
    xvfb-run -a -s "-screen 0 1280x800x24" python3 build/measure-perf-desktop.py artifacts/publish-desktop-linux-x64/LogLens

Load time is the app's own, from its diagnostics log. The times of a filter, a page and a new event are from the input (or the write) to the
first changed pixel of the event list, so they include layout and drawing. On Xvfb drawing is done by the CPU.
"""
import argparse
import ctypes as c
import os
import random
import re
import shutil
import statistics
import subprocess
import sys
import tempfile
import time
from datetime import datetime, timedelta

X = c.CDLL("libX11.so.6")
XT = c.CDLL("libXtst.so.6")
X.XOpenDisplay.restype = c.c_void_p
X.XDefaultRootWindow.restype = c.c_ulong
X.XDefaultRootWindow.argtypes = [c.c_void_p]
X.XStringToKeysym.restype = c.c_ulong
X.XKeysymToKeycode.argtypes = [c.c_void_p, c.c_ulong]
X.XKeysymToKeycode.restype = c.c_ubyte
X.XFlush.argtypes = [c.c_void_p]
X.XSetInputFocus.argtypes = [c.c_void_p, c.c_ulong, c.c_int, c.c_ulong]
X.XFree.argtypes = [c.c_void_p]
XT.XTestFakeKeyEvent.argtypes = [c.c_void_p, c.c_uint, c.c_int, c.c_ulong]
XT.XTestFakeMotionEvent.argtypes = [c.c_void_p, c.c_int, c.c_int, c.c_int, c.c_ulong]
XT.XTestFakeButtonEvent.argtypes = [c.c_void_p, c.c_uint, c.c_int, c.c_ulong]


class XImage(c.Structure):
    _fields_ = [("width", c.c_int), ("height", c.c_int), ("xoffset", c.c_int), ("format", c.c_int), ("data", c.c_void_p),
                ("byte_order", c.c_int), ("bitmap_unit", c.c_int), ("bitmap_bit_order", c.c_int), ("bitmap_pad", c.c_int),
                ("depth", c.c_int), ("bytes_per_line", c.c_int)]


X.XGetImage.restype = c.POINTER(XImage)
X.XGetImage.argtypes = [c.c_void_p, c.c_ulong, c.c_int, c.c_int, c.c_uint, c.c_uint, c.c_ulong, c.c_int]

# The window is made 1280 x 800 at the top left. These are inside it: the rows of the list left of the details pane, and the ERR level button.
LIST = (0, 280, 760, 480)


class Display:
    def __init__(self):
        self.d = X.XOpenDisplay(None)
        if not self.d:
            sys.exit("No X display. Run under xvfb-run.")
        self.root = X.XDefaultRootWindow(self.d)

    def pixels(self, box=LIST):
        image = X.XGetImage(self.d, self.root, *box, 0xFFFFFFFF, 2)
        data = c.string_at(image.contents.data, image.contents.bytes_per_line * image.contents.height)
        X.XFree(image.contents.data)
        X.XFree(image)
        return data

    def key(self, *names):
        codes = [X.XKeysymToKeycode(self.d, X.XStringToKeysym(n.encode())) for n in names]
        for code in codes:
            XT.XTestFakeKeyEvent(self.d, code, 1, 0)
        for code in reversed(codes):
            XT.XTestFakeKeyEvent(self.d, code, 0, 0)
        X.XFlush(self.d)

    def text(self, value):
        symbols = {" ": "space", "@": "at", "'": "apostrophe", "%": "percent", "=": "equal", ">": "greater"}
        for ch in value:
            name = symbols.get(ch, ch)
            if ch in "@%>":
                self.key("Shift_L", {"@": "2", "%": "5", ">": "period"}[ch])
            else:
                self.key(name)
        time.sleep(0.02)

    def click(self, x, y):
        XT.XTestFakeMotionEvent(self.d, -1, x, y, 0)
        XT.XTestFakeButtonEvent(self.d, 1, 1, 0)
        XT.XTestFakeButtonEvent(self.d, 1, 0, 0)
        XT.XTestFakeMotionEvent(self.d, -1, 1270, 5, 0)  # away from what is measured: no hover
        X.XFlush(self.d)

    def until_changed(self, before, timeout=10.0, box=LIST):
        start = time.perf_counter()
        while self.pixels(box) == before:
            if time.perf_counter() - start > timeout:
                raise TimeoutError("the list did not change")
        return (time.perf_counter() - start) * 1000

    def until_still(self, quiet=0.7, timeout=30.0):
        last, since, start = self.pixels(), time.perf_counter(), time.perf_counter()
        while time.perf_counter() - since < quiet:
            time.sleep(0.05)
            now = self.pixels()
            if now != last:
                last, since = now, time.perf_counter()
            if time.perf_counter() - start > timeout:
                raise TimeoutError("the list keeps changing")
        return last


LEVELS = ["INF", "INF", "INF", "INF", "DBG", "DBG", "VRB", "WRN", "ERR"]
MESSAGES = ["HTTP GET /api/orders/{0} responded 200 in {1} ms", "Order {0} shipped to customer {1}",
            "Retry 2/3 for payment gateway after timeout of {1} ms", "Cache hit for key product:{0}",
            "Payment failed for order {0}", "Failed to deserialize message {0} from queue", "User {1} signed in from 10.0.{1}.{0}"]
TRACE = ("System.InvalidOperationException: Sequence contains no matching element\n"
         "   at Shop.Payments.PaymentService.Charge(Order order) in /src/Shop/Payments/PaymentService.cs:line 87\n"
         "   at Shop.Orders.OrderHandler.Handle(OrderCreated message) in /src/Shop/Orders/OrderHandler.cs:line 41\n")


def line(at, level, message):
    return f"{at:%Y-%m-%d %H:%M:%S}.{at.microsecond // 1000:03d} +05:30 [{level}] {message}\n"


def write_log(path, megabytes):
    """The same shape as the log of build/measure-perf.ps1: mostly INF and DBG, half of the errors with a stack trace."""
    rnd, at, written, limit = random.Random(42), datetime(2026, 11, 13, 8), 0, megabytes * 1024 * 1024
    with open(path, "w", encoding="utf-8", newline="\n") as out:
        while written < limit:
            at += timedelta(milliseconds=rnd.randrange(1, 400))
            level = rnd.choice(LEVELS)
            text = line(at, level, rnd.choice(MESSAGES).format(rnd.randrange(100000), rnd.randrange(1000)))
            if level == "ERR" and rnd.random() < 0.5:
                text += TRACE
            out.write(text)
            written += len(text)


def memory(pid):
    with open(f"/proc/{pid}/status") as status:
        values = dict(line.split(":", 1) for line in status)
    return tuple(int(values[name].split()[0]) // 1024 for name in ("VmRSS", "VmHWM"))


def find_window(pid, timeout=30.0):
    """The id of the window of the process, once it is shown."""
    start = time.perf_counter()
    while time.perf_counter() - start < timeout:
        found = subprocess.run(["xdotool", "search", "--onlyvisible", "--pid", str(pid)], capture_output=True, text=True).stdout.split()
        if found:
            return int(found[-1])
        time.sleep(0.005)
    raise TimeoutError("no window")


def read_log_line(folder, pattern, timeout=180.0):
    start = time.perf_counter()
    while time.perf_counter() - start < timeout:
        for root, _, files in os.walk(folder):
            for name in files:
                if name.endswith(".txt") and os.path.basename(root) == "logs":
                    with open(os.path.join(root, name), encoding="utf-8", errors="replace") as log:
                        if match := re.search(pattern, log.read()):
                            return match
        time.sleep(0.05)
    raise TimeoutError(f"the diagnostics log has no line like {pattern}")


def start(exe, data, *files):
    return subprocess.Popen([exe, "--data-dir", data, "--new-window", *files], stdout=subprocess.DEVNULL)


def stop(process):
    process.terminate()
    try:
        process.wait(5)
    except subprocess.TimeoutExpired:
        process.kill()


def stats(values):
    ordered = sorted(values)
    return f"median {statistics.median(ordered):.0f} ms, 95 % {ordered[int((len(ordered) - 1) * 0.95)]:.0f} ms, max {ordered[-1]:.0f} ms"


def measure(display, exe, work, size, steps, trials):
    log = os.path.join(work, f"perf-{size}mb.log")
    write_log(log, size)
    data = os.path.join(work, f"data-{size}")
    began = time.perf_counter()
    app = start(exe, data, log)
    try:
        window = find_window(app.pid)
        shown = (time.perf_counter() - began) * 1000
        match = read_log_line(data, r"Read a log of (\d+) events in (\d+) ms")
        total = (time.perf_counter() - began) * 1000
        print(f"\n--- {size} MB, {int(match[1]):,} events ---")
        print(f"window shown after {shown:.0f} ms; log read in {match[2]} ms (NFR-{'2: < 1000' if size < 100 else '3: < 5000'}), "
              f"{total:.0f} ms after the start")

        subprocess.run(["xdotool", "windowmove", str(window), "0", "0", "windowsize", str(window), "1280", "800"], check=True)
        X.XSetInputFocus(display.d, window, 1, 0)
        display.click(1270, 5)
        display.until_still()
        time.sleep(2)  # what reading left behind is collected a second after the load
        rss, peak = memory(app.pid)
        print(f"memory: {rss} MB resident 3 s after loading, {peak} MB at the peak" + ("" if size > 30 else " (NFR-5: < 250)"))

        # NFR-6: a page at a time, from the top. The first click gives the list the focus.
        display.click(400, 500)
        display.key("Control_L", "Home")
        display.until_still()
        pages = []
        for _ in range(steps):
            before = display.pixels()
            display.key("Next")
            pages.append(display.until_changed(before))
            time.sleep(0.01)
        print(f"Page Down to the redrawn list, {steps} times: {stats(pages)} (NFR-6)")
        jumps = []
        for i in range(20):
            before = display.pixels()
            display.key("Control_L", "End" if i % 2 == 0 else "Home")
            jumps.append(display.until_changed(before))
            display.until_still(0.2)
        print(f"jump to the other end, 20 times: {stats(jumps)}")

        # NFR-4: a text filter in the query bar (Enter applies it at once), and Esc to clear it.
        filters = []
        for _ in range(5):
            display.key("Control_L", "l")
            display.key("Control_L", "a")
            display.text("@m like '%gateway%'")
            before = display.pixels()
            display.key("Return")
            filters.append(display.until_changed(before))
            display.until_still()
            display.key("Control_L", "l")
            display.key("Control_L", "a")
            display.key("BackSpace")
            display.key("Return")
            display.until_still()
        print(f"text filter to the filtered list, 5 times: {stats(filters)} (NFR-4: < 300 for 250 k events)")

        # NFR-7: with tail on, one line at a time is appended.
        display.key("Control_L", "t")
        display.click(400, 500)
        display.key("Control_L", "End")
        display.until_still()
        latency = []
        at = datetime(2026, 12, 1)
        with open(log, "a", encoding="utf-8", newline="\n") as out:
            for i in range(trials):
                time.sleep(random.uniform(0.3, 1.3))  # not in step with the polling
                before = display.pixels()
                out.write(line(at + timedelta(seconds=i), "ERR", f"appended event {i}"))
                out.flush()
                latency.append(display.until_changed(before))
                display.until_still(0.3)
        print(f"new line to the drawn event, {trials} times: {stats(latency)} (NFR-7: < 1000)")
    finally:
        stop(app)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("exe", help="the published LogLens executable")
    parser.add_argument("--sizes", type=int, nargs="+", default=[30, 100], help="log sizes in MB")
    parser.add_argument("--steps", type=int, default=100, help="pages to scroll")
    parser.add_argument("--trials", type=int, default=10, help="lines to append")
    options = parser.parse_args()
    exe = os.path.abspath(options.exe)
    display = Display()
    work = tempfile.mkdtemp(prefix="loglens-perf-")
    try:
        # NFR-1: cold start to a window, with nothing to open. "Cold" as far as this goes without dropping the file cache.
        starts = []
        for i in range(5):
            began = time.perf_counter()
            app = start(exe, os.path.join(work, f"start-{i}"))
            try:
                find_window(app.pid)
                starts.append((time.perf_counter() - began) * 1000)
            finally:
                stop(app)
        print(f"start to a shown window, 5 times: {stats(starts)} (NFR-1: < 2000)")
        for size in options.sizes:
            measure(display, exe, work, size, options.steps, options.trials)
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
