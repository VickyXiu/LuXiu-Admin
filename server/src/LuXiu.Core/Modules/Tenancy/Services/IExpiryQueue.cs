namespace LuXiu.Core;

/// <summary>到期提醒入队。</summary>
public interface IExpiryQueue
{
    /// <summary>按提醒批次写入接收域。已入队返回真，未配置可用渠道或无接收人时返回假。</summary>
    bool Enqueue(Store store, Tenant tenant, ExpiryDelivery delivery);
}
