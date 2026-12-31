namespace LuXiu.Core;

/// <summary>账号在当前企业中的界面偏好与首选语种。</summary>
public sealed class AccountPreferenceService(Access access, LanguageService languages)
{
    private UserPreference Current()
    {
        var uid = access.User.Id;
        return access.Current.Rows<UserPreference>().First(x => x.UserId == uid)
            ?? new UserPreference { UserId = uid, Language = access.User.TenantId == access.Tenant.Id ? access.User.LanguageCode ?? "" : "" };
    }

    private static PreferenceInput ViewOf(UserPreference p) => new(p.Theme, p.Mode, p.SidebarCollapsed, p.Language, p.ExtraJson)
    {
        LayoutMode = p.LayoutMode, DarkSidebar = p.DarkSidebar, TabStyle = p.TabStyle,
        ContentWidth = p.ContentWidth, TableDensity = p.TableDensity
    };

    /// <summary>读取当前租户内的个人偏好。</summary>
    public PreferenceInput Read() => ViewOf(Current());

    /// <summary>保存个人偏好，语种变更在下次登录使用。</summary>
    public PreferenceInput Save(PreferenceInput input)
    {
        static Fault Invalid(string field) => new(ErrorCodes.FieldFormatInvalid, ("field", field));
        if (input.Theme is not (null or "" or "red" or "amber" or "yellow" or "green" or "celadon" or "sky" or "purple"))
            throw Invalid("theme");
        if (input.Mode is not (null or "" or "light" or "dark")) throw Invalid("mode");
        if (input.LayoutMode is not (null or "SIDE" or "TOP" or "MIX")) throw Invalid("layoutMode");
        if (input.TabStyle is not (null or "CARD" or "CHROME" or "PLAIN")) throw Invalid("tabStyle");
        if (input.ContentWidth is not (null or "FLUID" or "FIXED")) throw Invalid("contentWidth");
        if (input.TableDensity is not (null or "COMPACT" or "DEFAULT" or "RELAXED")) throw Invalid("tableDensity");
        if (input.ExtraJson != null)
        {
            if (input.ExtraJson.Length > 2000) throw Invalid("extraJson");
            try
            {
                using var json = JsonDocument.Parse(input.ExtraJson);
                if (json.RootElement.ValueKind != JsonValueKind.Object) throw Invalid("extraJson");
            }
            catch (JsonException) { throw Invalid("extraJson"); }
        }
        if (!string.IsNullOrEmpty(input.Language) && !languages.Available(access.Tenant).Any(l => l.Code == input.Language))
            throw new Fault(ErrorCodes.LanguageInvalid);
        var store = access.Current;
        return store.Atomic(() =>
        {
            var p = Current();
            p.Theme = input.Theme ?? p.Theme;
            p.Mode = input.Mode ?? p.Mode;
            p.SidebarCollapsed = input.SidebarCollapsed ?? p.SidebarCollapsed;
            p.Language = input.Language ?? p.Language;
            p.ExtraJson = input.ExtraJson ?? p.ExtraJson;
            if (input.LayoutModeSpecified) p.LayoutMode = input.LayoutMode;
            if (input.DarkSidebarSpecified) p.DarkSidebar = input.DarkSidebar;
            if (input.TabStyleSpecified) p.TabStyle = input.TabStyle;
            if (input.ContentWidthSpecified) p.ContentWidth = input.ContentWidth;
            if (input.TableDensitySpecified) p.TableDensity = input.TableDensity;
            if (p.Id == 0) store.Add(p);
            else store.Save(p, p.Version);
            if (input.Language != null && access.User.TenantId == access.Tenant.Id && (access.User.LanguageCode ?? "") != p.Language)
            {
                access.User.LanguageCode = p.Language.Length == 0 ? null : p.Language;
                store.Save(access.User, access.User.Version);
            }
            return ViewOf(p);
        });
    }

    internal PreferredLanguage Preference() => new(access.User.LanguageCode);

    internal PreferredLanguage Prefer(PreferredLanguage input)
    {
        if (access.User.TenantId != access.Tenant.Id) throw Fault.Denied();
        if (!string.IsNullOrEmpty(input.Code) && !languages.Available(access.Tenant).Any(l => l.Code == input.Code))
            throw new Fault(ErrorCodes.LanguageInvalid);
        access.User.LanguageCode = string.IsNullOrEmpty(input.Code) ? null : input.Code;
        access.Current.Atomic(() =>
        {
            access.Current.Save(access.User, access.User.Version);
            var uid = access.User.Id;
            var preference = access.Current.Rows<UserPreference>().First(p => p.UserId == uid);
            if (preference != null)
            {
                preference.Language = access.User.LanguageCode ?? "";
                access.Current.Save(preference, preference.Version);
            }
            return true;
        });
        return Preference();
    }
}
