using System.Globalization;
using System.Security.Cryptography;

namespace LuXiu.Application;

/// <summary>审批单号按上海自然日标记日期，随机段独立于实例主键，排除易混淆字符。</summary>
internal static class OaSerialNumber
{
    internal static string Create(DateTime utc)
    {
        var day = ExpiryCalendar.ToShanghaiTime(utc).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var suffix = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 12);
        return $"OA-{day}-{suffix}";
    }
}
