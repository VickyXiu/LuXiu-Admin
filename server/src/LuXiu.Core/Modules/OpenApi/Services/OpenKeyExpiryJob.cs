namespace LuXiu.Core;

/// <summary>清理过期签名请求并停用到期应用，企业间不共享连接或过滤条件。</summary>
public sealed class OpenKeyExpiryJob(Database db)
{
    /// <summary>仅由宿主的开放接口巡检任务调用。</summary>
    public void Run(DateTime now, CancellationToken cancellation)
    {
        foreach (var tenant in db.ActiveWorkspaces())
        {
            cancellation.ThrowIfCancellationRequested();
            var store = db.For(tenant);
            store.Db.Deleteable<OpenRequest>().Where(x => x.TenantId == tenant.Id && x.ExpiresAt <= now).ExecuteCommand();
            foreach (var app in store.Rows<OpenApiApp>().Where(a => a.Status == 1 && a.ExpireTime <= now).ToList())
            {
                app.Status = 2;
                store.Save(app, app.Version);
            }
        }
    }
}
