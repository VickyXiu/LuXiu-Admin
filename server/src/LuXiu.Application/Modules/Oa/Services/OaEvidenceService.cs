namespace LuXiu.Application;

/// <summary>证据原件由文件存储托管。业务引用与审批记录同事务创建。</summary>
internal sealed class OaEvidenceService : IFileReference
{
    public bool InUse(Store store, long fileId)
    {
        var fragment = fileId.ToString();
        return store.Rows<OaRecord>().Where(r => r.SignatureFileId == fileId ||
            r.AttachmentIdsJson != null && r.AttachmentIdsJson.Contains(fragment)).ToList()
            .Any(r => r.SignatureFileId == fileId || r.AttachmentIds.Contains(fileId));
    }

    internal static void Check(Store store, FileService files, long userId, long taskId,
        long[]? attachments, long? signatureId, bool mustSign)
    {
        var ids = attachments ?? [];
        if (ids.Length > 20 || ids.Distinct().Count() != ids.Length || ids.Any(id => id <= 0 || id == signatureId))
            throw new Fault(ErrorCodes.OaAttachmentInvalid);
        if (mustSign && signatureId == null) throw new Fault(ErrorCodes.OaSignatureRequired);
        var tenant = store.Owner;
        foreach (var id in ids.Concat(signatureId is long signature ? [signature] : []).Order())
        {
            var error = new Fault(id == signatureId ? ErrorCodes.OaSignatureRequired : ErrorCodes.OaAttachmentInvalid);
            // 与回收、清理操作串行，避免校验后文件先于记录被移除。
            store.Db.Updateable<FileObject>().SetColumns(f => f.Version == f.Version)
                .Where(f => f.Id == id && f.TenantId == tenant && !f.IsDeleted).ExecuteCommand();
            var row = store.Rows<FileObject>().First(f => f.Id == id && f.TrashedAt == null) ?? throw error;
            if (row.BizType == "OA_EVIDENCE")
            {
                if (row.BizId != taskId.ToString() || row.CreatedBy != userId) throw error;
            }
            else files.CheckAttachment(id, "LIBRARY");
            if (id == signatureId)
            {
                var bytes = SignatureBytes(files, store, userId, row);
                // 文件库的魔数只识别预览类型。签名必须能完整解码，先限制像素数再分配像素缓冲。
                using var codec = SkiaSharp.SKCodec.Create(new MemoryStream(bytes, writable: false));
                if (codec == null || codec.Info.Width is <= 0 or > 4096 || codec.Info.Height is <= 0 or > 4096 ||
                    (long)codec.Info.Width * codec.Info.Height > 4_194_304 || codec.FrameCount > 1)
                    throw new Fault(ErrorCodes.OaSignatureRequired);
                using var bitmap = new SkiaSharp.SKBitmap(codec.Info.Width, codec.Info.Height);
                if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SkiaSharp.SKCodecResult.Success)
                    throw new Fault(ErrorCodes.OaSignatureRequired);
            }
        }
    }

    internal static string Signature(FileService files, Store store, long userId, long fileId)
    {
        var row = store.Get<FileObject>(fileId);
        var image = SignatureBytes(files, store, userId, row);
        return $"data:{row.PreviewType};base64,{Convert.ToBase64String(image)}";
    }

    private static byte[] SignatureBytes(FileService files, Store store, long userId, FileObject row)
    {
        if (row.CreatedBy != userId || row.PreviewType is not ("image/png" or "image/jpeg" or "image/webp"))
            throw new Fault(ErrorCodes.OaSignatureRequired);
        if (row.SizeBytes > 1024 * 1024) throw new Fault(ErrorCodes.OaSignatureRequired);
        using var input = files.Open(store, row, CancellationToken.None, seek: true).GetAwaiter().GetResult().Stream;
        if (input.Length > 1024 * 1024 || FilePreviewService.Detect(input, row.OriginalName) != row.PreviewType)
            throw new Fault(ErrorCodes.OaSignatureRequired);
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }
}
