namespace Unieditor.Avalonia.Tests;

internal static class TestImages
{
    // A valid 64x32 opaque red PNG used to exercise decode paths without touching disk.
    public static readonly byte[] Png64x32 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAEAAAAAgCAYAAACinX6EAAAAWElEQVR4nO3QMREAMBDDsPAn/YWhoR60+7zb7mfTAVoDdIDWAB2gNUAHaA3QAVoDdIDWAB2gNUAHaA3QAVoDdIDWAB2gNUAHaA3QAVoDdIDWAB2gNUAHaA8g8vDiJft7OwAAAABJRU5ErkJggg==");
}
