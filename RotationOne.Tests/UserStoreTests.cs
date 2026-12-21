using VersuzMusicPlanner.Services;
using Xunit;

namespace RotationOne.Tests;

public class UserStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _usersFile;

    public UserStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RotationOneTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _usersFile = Path.Combine(_tempDir, "users.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void CreateAndVerify_UsesPbkdf2AndValidatesCorrectPassword()
    {
        var account = UserStore.Create("dj_alex", "DJ Alex", "StrongP@ss123", isAdmin: false, new[] { "Playlists" });

        Assert.True(UserStore.Verify(account, "StrongP@ss123"));
        Assert.False(UserStore.Verify(account, "wrong-password"));
        Assert.NotEqual("StrongP@ss123", account.PasswordHash);
    }

    [Fact]
    public void Load_WhenFileDoesNotExist_CreatesDefaultAdmin()
    {
        var store = new UserStore(_usersFile);
        var users = store.Load();

        Assert.Single(users);
        Assert.Equal("admin", users[0].UserName);
        Assert.True(File.Exists(_usersFile));
    }

    [Fact]
    public void Load_WhenFileIsCorrupt_ThrowsInsteadOfResettingToDefaultAdmin()
    {
        File.WriteAllText(_usersFile, "{ invalid json !!!");
        var store = new UserStore(_usersFile);

        Assert.Throws<InvalidDataException>(() => store.Load());
    }
}
