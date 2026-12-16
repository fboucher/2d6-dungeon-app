using Android.App;
using Android.Content;
using Android.Provider;
using c5m._2d6Dungeon.UI.Files;

namespace c5m._2d6Dungeon.Mobile.Files;

public sealed partial class DeviceFileExchange
{
    private const int CreateDocumentRequest = 0x2D61;

    // One save dialog at a time; the activity reports its result here
    private static TaskCompletionSource<(Result Code, Intent? Data)>? pending;

    /// <summary>Called by the activity for every result. Returns true when the result was the save dialog's.</summary>
    internal static bool OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != CreateDocumentRequest)
        {
            return false;
        }

        pending?.TrySetResult((resultCode, data));
        return true;
    }

    /// <summary>
    /// The Storage Access Framework create-document dialog: the player picks the place, so the app needs no
    /// storage permission and gets write access to that one file only.
    /// </summary>
    private static async Task<FileSaveResult> SaveToDeviceAsync(string fileName, string contentType, byte[] bytes)
    {
        var activity = Platform.CurrentActivity;
        if (activity is null)
        {
            return FileSaveResult.Failed("The save dialog could not be opened because the app is not in front.");
        }

        if (pending is { Task.IsCompleted: false })
        {
            return FileSaveResult.Failed("A save dialog is already open.");
        }

        Android.Net.Uri? target = null;
        try
        {
            var request = new TaskCompletionSource<(Result Code, Intent? Data)>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending = request;

            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType(contentType);
            intent.PutExtra(Intent.ExtraTitle, fileName);
            activity.StartActivityForResult(intent, CreateDocumentRequest);

            var (code, data) = await request.Task;
            if (code != Result.Ok || data?.Data is null)
            {
                return FileSaveResult.Cancelled();
            }

            target = data.Data;
            var resolver = activity.ContentResolver
                ?? throw new InvalidOperationException("The content resolver is not available.");

            // "wt" truncates: the player may have picked a file that exists
            await using (var output = resolver.OpenOutputStream(target, "wt")
                ?? throw new IOException("The chosen location could not be opened for writing."))
            {
                await output.WriteAsync(bytes);
                await output.FlushAsync();
            }

            return FileSaveResult.Saved();
        }
        catch (Exception ex)
        {
            RemoveEmptyDocument(activity, target);
            return FileSaveResult.Failed($"The file could not be saved ({ex.Message}).");
        }
        finally
        {
            pending = null;
        }
    }

    // A failed write leaves the empty document the dialog just created: take it away again when possible
    private static void RemoveEmptyDocument(Activity activity, Android.Net.Uri? target)
    {
        if (target is null || activity.ContentResolver is null)
        {
            return;
        }

        try
        {
            DocumentsContract.DeleteDocument(activity.ContentResolver, target);
        }
        catch (Exception)
        {
            // Best effort only; the save already failed and says so
        }
    }
}
