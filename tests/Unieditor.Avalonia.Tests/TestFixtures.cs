namespace Unieditor.Avalonia.Tests;

internal static class TestFixtures
{
    public static string DirectoryPath => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static string PathOf(string fileName) => Path.Combine(DirectoryPath, fileName);

    public static byte[] BytesOf(string fileName) => File.ReadAllBytes(PathOf(fileName));
}
