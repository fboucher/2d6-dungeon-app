namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>
/// The file exchange needs the MAUI workloads and a device, so these tests read its source. Only the emulator
/// shows that the dialogs work (issue #286).
/// </summary>
public class FileExchangeContractTests
{
    // Settings and both pickers inject IFileExchange: the host must register it for every target
    [Fact]
    public void The_host_registers_the_device_file_exchange_for_every_target()
    {
        var program = MobileSources.Read("MauiProgram.cs");

        Assert.Contains("AddSingleton<IFileExchange, DeviceFileExchange>()", program);
        Assert.DoesNotContain("#if ANDROID", program);
        Assert.True(File.Exists(Path.Combine(MobileSources.App, "Platforms", "Android", "DeviceFileExchange.Android.cs")));
        Assert.True(File.Exists(Path.Combine(MobileSources.App, "Platforms", "Windows", "DeviceFileExchange.Windows.cs")));
    }

    [Fact]
    public void Import_opens_the_picker_from_code_and_accepts_any_file_type()
    {
        var source = MobileSources.Read("Files", "DeviceFileExchange.cs");

        Assert.Contains("CanPickFromCode => true", source);
        Assert.Contains("FilePicker.Default.PickAsync(", source);
        // A FileTypes filter would hide .json files that Android reports as text or octet-stream
        Assert.DoesNotContain("FileTypes", source);
    }

    [Fact]
    public void Export_uses_the_create_document_dialog_and_no_storage_permission()
    {
        var android = MobileSources.Read("Platforms", "Android", "DeviceFileExchange.Android.cs");
        var manifest = MobileSources.Read("Platforms", "Android", "AndroidManifest.xml");

        Assert.Contains("Intent.ActionCreateDocument", android);
        Assert.Contains("FileSaveResult.Cancelled()", android);
        Assert.Contains("FileSaveResult.Failed(", android);
        Assert.DoesNotContain("STORAGE", manifest);
        Assert.DoesNotContain("MANAGE_EXTERNAL", manifest);
        Assert.Contains("DeviceFileExchange.OnActivityResult(", MobileSources.Read("Platforms", "Android", "MainActivity.cs"));
    }

    [Fact]
    public void The_windows_debug_target_says_it_cannot_export()
    {
        var windows = MobileSources.Read("Platforms", "Windows", "DeviceFileExchange.Windows.cs");

        Assert.Contains("NotSupported(", windows);
    }
}
