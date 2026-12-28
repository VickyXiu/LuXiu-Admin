using Yitter.IdGenerator;

/// <summary>进程启动时固定的发号位分配及多实例租约标识。</summary>
public sealed record SnowIdSettings(int WorkerId, int WorkerIdBitLength, int SeqBitLength, string WorkerPrefix)
{
    private static readonly object Sync = new();
    private static SnowIdSettings? initialized;

    /// <summary>按独立位宽和总位宽限制校验配置，拒绝混入缓存清理前缀。</summary>
    public static SnowIdSettings Read(IConfigurationRoot cfg)
    {
        var worker = InfrastructureRegistration.ResolveWorkerId(cfg);
        var bits = cfg.Number("SnowId:WorkerIdBitLength", 1, 15);
        var seq = cfg.Number("SnowId:SeqBitLength", 3, 21);
        if (bits + seq > 22)
            throw new InvalidOperationException("SnowId:WorkerIdBitLength + SnowId:SeqBitLength must not exceed 22.");
        var prefix = cfg.RequiredText("SnowId:WorkerPrefix");
        if (prefix is "dict" or "lang" or "permission" or "session" or "lock" ||
            prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.')))
            throw new InvalidOperationException("Invalid or reserved SnowId:WorkerPrefix.");
        return new(worker, bits, seq, prefix);
    }

    // Yitter 和 SqlSugar 都使用进程级静态入口。同进程的多个宿主必须共享序列，不得相互重置。
    internal void InitializeGenerator()
    {
        lock (Sync)
        {
            if (initialized != null)
            {
                if (initialized.WorkerId != WorkerId || initialized.WorkerIdBitLength != WorkerIdBitLength ||
                    initialized.SeqBitLength != SeqBitLength)
                    throw new InvalidOperationException("Conflicting SnowId layouts or worker IDs in one process.");
                return;
            }
            YitIdHelper.SetIdGenerator(new IdGeneratorOptions((ushort)WorkerId)
            {
                WorkerIdBitLength = (byte)WorkerIdBitLength,
                SeqBitLength = (byte)SeqBitLength
            });
            SqlSugar.StaticConfig.CustomSnowFlakeFunc = () => YitIdHelper.NextId();
            initialized = this;
        }
    }
}
