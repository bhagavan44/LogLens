namespace LogLens.Infrastructure.Tests;

public class CommandLineTests
{
    private static readonly string WorkingDirectory = OsPath(@"C:\work");

    [Fact]
    public void No_arguments_means_no_files()
    {
        var commandLine = CommandLine.Parse([], WorkingDirectory);

        Assert.Empty(commandLine.Files);
        Assert.Null(commandLine.DataDir);
    }

    [Fact]
    public void Files_are_made_absolute_against_the_working_directory()
    {
        var commandLine = CommandLine.Parse(["app.log", OsPath(@"D:\logs\other.txt"), OsPath(@"..\up.txt")], WorkingDirectory);

        Assert.Equal([OsPath(@"C:\work\app.log"), OsPath(@"D:\logs\other.txt"), OsPath(@"C:\up.txt")], commandLine.Files);
    }

    [Fact]
    public void Data_dir_takes_the_next_argument_which_is_not_a_file()
    {
        var commandLine = CommandLine.Parse(["--data-dir", OsPath(@"D:\scratch"), "app.log"], WorkingDirectory);

        Assert.Equal(OsPath(@"D:\scratch"), commandLine.DataDir);
        Assert.Equal([OsPath(@"C:\work\app.log")], commandLine.Files);
    }

    [Fact]
    public void Unknown_switches_and_blank_arguments_are_ignored()
    {
        var commandLine = CommandLine.Parse(["--whatever", " ", "app.log"], WorkingDirectory);

        Assert.Equal([OsPath(@"C:\work\app.log")], commandLine.Files);
        Assert.Null(commandLine.DataDir);
    }

    [Theory]
    [InlineData("--merge", "a.log", "b.log")]
    [InlineData("a.log", "--MERGE", "b.log")]
    [InlineData("a.log", "b.log", "--merge")]
    public void Merge_asks_for_one_merged_view_wherever_it_stands(params string[] args)
    {
        var commandLine = CommandLine.Parse(args, WorkingDirectory);

        Assert.True(commandLine.Merge);
        Assert.Equal([OsPath(@"C:\work\a.log"), OsPath(@"C:\work\b.log")], commandLine.Files);
        Assert.False(CommandLine.Parse(["a.log", "b.log"], WorkingDirectory).Merge);
    }

    [Fact]
    public void A_handed_over_launch_keeps_merge()
    {
        var request = new Instances.LaunchRequest(WorkingDirectory, ["--merge", "a.log", "b.log"]);

        Assert.True(request.Resolve().Merge);
        Assert.Equal([OsPath(@"C:\work\a.log"), OsPath(@"C:\work\b.log")], request.ResolvePaths());
    }

    [Theory]
    [InlineData("--data-dir")]
    [InlineData("--data-dir", "--other")]
    public void Data_dir_without_a_folder_is_empty_rather_than_absent(params string[] args)
    {
        var commandLine = CommandLine.Parse(args, WorkingDirectory);

        Assert.Equal(string.Empty, commandLine.DataDir);
        Assert.Empty(commandLine.Files);
    }
}
