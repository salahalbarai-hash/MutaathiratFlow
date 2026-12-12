using Android.Content;
using TamweelFlow.Services;
using FileProvider = AndroidX.Core.Content.FileProvider;

namespace TamweelFlow.Platforms.Android;

/// <summary>
/// خدمة فتح ملفات PDF ومشاركة صور التقارير والملفات عبر قائمة المشاركة الرسمية في أندرويد مع إرفاق الوصف.
/// </summary>
public sealed class AndroidShareHelperService : IShareHelperService
{
    public async Task OpenPdfAsync(string pdfPath)
    {
        await Launcher.Default.OpenAsync(new OpenFileRequest("معاينة وطباعة التقرير", new ReadOnlyFile(pdfPath)));
    }

    public async Task ShareReportImageAsync(string pngPath, string title)
    {
        if (TryLaunchImageChooserWithCaption(pngPath, title))
        {
            return;
        }

        await ShareFileAsync(pngPath, title);
    }

    public async Task ShareFileAsync(string filePath, string title)
    {
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = title,
            File = new ShareFile(filePath)
        });
    }

    private static bool TryLaunchImageChooserWithCaption(string pngPath, string title)
    {
        try
        {
            var context = global::Android.App.Application.Context;
            var javaFile = new Java.IO.File(pngPath);
            var authority = $"{context.PackageName}.fileProvider";
            var contentUri = FileProvider.GetUriForFile(context, authority, javaFile);
            if (contentUri is null)
            {
                return false;
            }

            var sendIntent = new Intent(Intent.ActionSend);
            sendIntent.SetType("image/png");
            sendIntent.PutExtra(Intent.ExtraStream, contentUri);
            sendIntent.PutExtra(Intent.ExtraText, title);
            sendIntent.AddFlags(ActivityFlags.GrantReadUriPermission);

            if (context.ContentResolver is not null)
            {
                sendIntent.ClipData = ClipData.NewUri(context.ContentResolver, title, contentUri);
            }

            var chooserIntent = Intent.CreateChooser(sendIntent, title);
            if (chooserIntent is null)
            {
                return false;
            }

            chooserIntent.AddFlags(ActivityFlags.GrantReadUriPermission);

            var currentActivity = Platform.CurrentActivity;
            if (currentActivity is not null)
            {
                currentActivity.StartActivity(chooserIntent);
            }
            else
            {
                chooserIntent.AddFlags(ActivityFlags.NewTask);
                context.StartActivity(chooserIntent);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
