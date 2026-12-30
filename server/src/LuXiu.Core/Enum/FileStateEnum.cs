namespace LuXiu.Core;

/// <summary>文件状态。</summary>
[DictEnum("file_state")]
public enum FileStateEnum
{
    /// <summary>可用。</summary>
    [Option("READY", "可用", "Available", "success")] Ready,
    /// <summary>回收站。</summary>
    [Option("TRASHED", "回收站", "In trash", "warning")] Trashed,
}
