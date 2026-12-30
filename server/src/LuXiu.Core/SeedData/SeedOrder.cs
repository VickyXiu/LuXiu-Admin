using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

/// <summary>依赖顺序越小越早执行，同序按完整类型名排序。</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SeedOrderAttribute(int order) : Attribute
{
    /// <summary>初始化顺序。</summary>
    public int Order { get; } = order;
}

/// <summary>主库全局种子。首次安装和后续启动使用同一个同步入口。</summary>
public interface IModuleSeed
{
    /// <summary>仅向主库同步定义。</summary>
    void Apply(Store main);
}

/// <summary>内置记录确定性标识。</summary>
public static class SeedId
{
    // 由实体类型和稳定业务键确定，保留低位区间，不受数组排序、启动时间和机器码影响。
    /// <summary>根据稳定的业务键推导主键。</summary>
    public static long For<T>(string key)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(typeof(T).Name + "\0" + key));
        return 1_000_000_000L + (long)(BinaryPrimitives.ReadUInt64BigEndian(digest) % 90_000_000_000UL);
    }
}
