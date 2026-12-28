namespace LuXiu.Core;

/// <summary>导航树和租户菜单设置。</summary>
public sealed class Menus(Database db, Access access, IMenuReports reports)
{
    /// <summary>构造导航树或可授权菜单树。</summary>
    public List<Menu> Tree(bool grants)
    {
        var source = access.Available;
        var allowed = source.Any(x => x.ReportId.HasValue) ? reports.AvailableReports() : [];
        var all = source.Where(x => x.ReportId == null || allowed.Contains(x.ReportId.Value) &&
            access.Permissions.Contains("report.view")).OrderBy(x => x.SortNo).ThenBy(x => x.Id).ToLookup(x => x.ParentId);

        List<Menu> Children(long parent)
        {
            List<Menu> result = [];
            foreach (var node in all[parent])
            {
                if (!grants && node.MenuType == "BUTTON") continue;
                if (!grants && !node.Visible) continue;
                if (!grants && node.Code is ("site-settings" or "auth-providers") && !access.CanViewBranding) continue;
                if (node.PermissionCode.Length != 0 && !access.Permissions.Contains(node.PermissionCode)) continue;
                node.Children = Children(node.Id);
                if (node.MenuType == "GROUP" && node.Children.Count == 0) continue;
                result.Add(node);
            }
            return result.OrderBy(n => n.SortNo).ToList();
        }
        return Children(0);
    }

    /// <summary>校验父级和作用域后保存菜单。</summary>
    public Menu Save(long? id, MenuInput input)
    {
        var main = access.Current;
        var item = id.HasValue ? main.Get<Menu>(id.Value) : new Menu();
        item.KeepAlive = Present(input.KeepAlive);
        item.AffixTab = Present(input.AffixTab);
        if (item.BuiltIn)
        {
            if (item.Code != input.Code || item.Scope != input.Scope || item.MenuType != input.MenuType ||
                input.PermissionCode != null && input.PermissionCode != item.PermissionCode)
                throw new Fault(ErrorCodes.MenuProtected);
            item.Title = Required(input.Title, 100);
            item.Visible = Present(input.Visible);
            item.SortNo = Present(input.SortNo);
            item.Status = Status(input.Status);
            item.TitleKey = Optional(input.TitleKey, 160);
            return main.Save(item, input.Version);
        }
        if (input.Scope != "COMMON" && !(access.Platform && input.Scope == "PLATFORM")) throw Fault.Denied();
        var permission = Optional(input.PermissionCode, 100);

        if (input.MenuType is not ("GROUP" or "ROUTE" or "BUTTON" or "EXTERNAL" or "REPORT")) throw new Fault(ErrorCodes.MenuTypeInvalid);
        if (permission.Length > 0 && permission.StartsWith("platform.", StringComparison.OrdinalIgnoreCase)
            != (input.Scope == "PLATFORM")) throw Fault.Denied();
        if (id != null && (item.Scope != input.Scope || item.PermissionCode != permission || item.MenuType != input.MenuType ||
            (item.BuiltIn && item.Code != input.Code))) throw new Fault(ErrorCodes.MenuProtected);
        var parent = Present(input.ParentId);
        var nodes = main.Rows<Menu>().ToList().ToDictionary(x => x.Id);
        var seen = new HashSet<long> { item.Id };
        for (long p = parent; p != 0;)
        {
            if (!seen.Add(p)) throw new Fault(ErrorCodes.MenuParentCycle);
            if (!nodes.TryGetValue(p, out var node) || node.MenuType == "BUTTON" ||
                (node.Scope != "COMMON" && node.Scope != input.Scope)) throw new Fault(ErrorCodes.MenuParentInvalid);
            p = node.ParentId;
        }
        if (input.MenuType == "BUTTON" && (permission.Length == 0 || !nodes.TryGetValue(parent, out var page)
            || page.MenuType != "ROUTE" || page.PermissionCode.Length == 0)) throw new Fault(ErrorCodes.MenuParentInvalid);
        if (permission.StartsWith("tenant.", StringComparison.OrdinalIgnoreCase)) throw Fault.Denied();
        if (!access.Platform && permission.Length != 0 && !access.Permissions.Contains(permission)) throw Fault.Denied();
        if (permission.Length > 0 && input.MenuType is not ("EXTERNAL" or "REPORT") && nodes.Values.Any(m => m.Id != item.Id &&
            m.PermissionCode.Equals(permission, StringComparison.OrdinalIgnoreCase))) throw Fault.Duplicate();
        item.ParentId = parent;
        item.Code = Key(input.Code);
        item.Scope = input.Scope;
        item.MenuType = input.MenuType;
        item.Title = Required(input.Title, 100);
        item.TitleKey = Optional(input.TitleKey, 160);
        item.Icon = Optional(input.Icon, 64);
        item.Url = item.OpenMode = null;
        item.ReportId = null;
        if (item.MenuType == "EXTERNAL")
        {
            var url = input.Url?.Trim();
            if (url is not { Length: > 0 and <= 200 } || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.IsLoopback ||
                uri.AbsoluteUri.Length > 200 || input.OpenMode is not ("NEW_WINDOW" or "EMBED"))
                throw new Fault(ErrorCodes.MenuExternalUrlInvalid);
            item.RoutePath = item.Url = uri.AbsoluteUri;
            item.OpenMode = input.OpenMode;
        }
        else if (item.MenuType == "REPORT")
        {
            if (input.ReportId is not long report || !reports.AvailableReports().Contains(report)) throw Fault.Missing();
            access.Require("report.view");
            item.ReportId = report;
            item.RoutePath = "/reports?reportId=" + report;
        }
        else item.RoutePath = Optional(input.RoutePath, 200);
        if (item.MenuType == "ROUTE" && (!item.RoutePath.StartsWith('/') || item.RoutePath.StartsWith("//") ||
            item.RoutePath.Contains('\\'))) throw new Fault(ErrorCodes.MenuRouteInvalid);
        item.Component = Optional(input.Component, 200);
        item.PermissionCode = permission;
        item.SortNo = Present(input.SortNo);
        item.Visible = Present(input.Visible);
        item.Status = Status(input.Status);
        return id == null ? main.Add(item) : main.Save(item, input.Version);
    }

    internal void EnsureUnused(long id)
    {
        if (db.Main.Rows<TenantPackage>().ToList().Any(x => x.MenuIds.Contains(id)) ||
            db.Main.Rows<TenantFeatureGrant>().ToList().Any(x => x.GrantedMenuIds.Contains(id)))
            throw new Fault(ErrorCodes.MenuInUse);
        if (access.Current.Rows<RoleMenu>().Any(x => x.MenuId == id)) throw new Fault(ErrorCodes.MenuInUse);
    }
}
