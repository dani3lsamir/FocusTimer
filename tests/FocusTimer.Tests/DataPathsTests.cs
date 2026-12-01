using FocusTimer.Core;

namespace FocusTimer.Tests;

public class DataPathsTests
{
    [Fact]
    public void Default_is_an_absolute_path_in_the_user_profile_never_the_current_folder()
    {
        var root = DataPaths.Default().Root;
        Assert.True(Path.IsPathRooted(root), root);
        Assert.Equal("FocusTimer", Path.GetFileName(root));
        Assert.NotEqual(Path.GetFullPath("FocusTimer"), root);
    }

    [Fact]
    public void Default_works_when_the_base_folder_does_not_exist_yet()
    {
        if (OperatingSystem.IsWindows()) return; // en Windows %LOCALAPPDATA% siempre existe
        using var dir = new TempDir();
        var fresh = Path.Combine(dir.Path, "share-not-created");
        var old = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        try
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", fresh);
            Assert.Equal(Path.Combine(fresh, "FocusTimer"), DataPaths.Default().Root);
        }
        finally { Environment.SetEnvironmentVariable("XDG_DATA_HOME", old); }
    }
}
