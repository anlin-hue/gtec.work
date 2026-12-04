using System.Reflection;
using GTec.Application.Storage.Interfaces;

namespace GTec.Procurix.Web.Infrastructure;

internal static class CloudStorageLargeUploadCompatExtensions
{
    public static async Task<string> CreateV4UploadSignedUrlCompatAsync(
        this ICloudStorageService storage,
        string objectName,
        string contentType,
        TimeSpan validFor,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var method = storage.GetType().GetMethod(
            "CreateV4UploadSignedUrlAsync",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: new[] { typeof(string), typeof(string), typeof(TimeSpan), typeof(CancellationToken) },
            modifiers: null);

        if (method == null)
            throw new NotSupportedException("目前的 Storage Provider 不支援大型檔案 Signed URL 直傳。");

        var result = method.Invoke(storage, new object?[] { objectName, contentType, validFor, cancellationToken });
        if (result is Task<string> task)
            return await task;

        throw new InvalidOperationException("Storage Provider 的 Signed URL 方法回傳型別不正確。");
    }

    public static async Task DownloadToCompatAsync(
        this ICloudStorageService storage,
        string objectName,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        if (destination == null || !destination.CanWrite)
            throw new ArgumentException("Destination stream 必須可寫入。", nameof(destination));

        var download = await storage.DownloadAsync(objectName, cancellationToken);
        if (download?.Content == null)
            throw new InvalidOperationException($"Cloud Storage 下載失敗：{objectName}");

        download.Content.Position = 0;
        await download.Content.CopyToAsync(destination, cancellationToken);
    }
}
