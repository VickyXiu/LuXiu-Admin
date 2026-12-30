namespace LuXiu.Application;

/// <summary>按物理库组合运营实体与租户业务实体。</summary>
internal sealed class ApplicationSchema : ISchemaPlan
{
    /// <summary>独立租户库初始基线，后续变更按版本迁移。</summary>
    private static readonly Type[] BusinessTables = [typeof(AuthProvider), typeof(UserIdentity),
        typeof(NotificationTemplate), typeof(UserOrganization), typeof(UserPreference), typeof(Organization), typeof(Position), typeof(User),
        typeof(Role), typeof(UserRole), typeof(RoleMenu), typeof(RoleOrg),
        typeof(Notice), typeof(NoticeReceipt), typeof(Notification), typeof(UserShortcut), typeof(FileObject),
        typeof(ReportDefinition), typeof(PrintTemplate), typeof(PrintTemplateVersion), typeof(OpenApiApp),
        typeof(OpenApiCallLog), typeof(FormSchema), typeof(Region), typeof(Menu), typeof(DictType), typeof(DictItem), typeof(Language), typeof(LangText),
        typeof(Parameter), typeof(StorageConfig), typeof(ReportDataset), typeof(ReportDatasetGrant), typeof(ScheduledTask),
        typeof(ScheduledTaskLog), typeof(InterfacePack), typeof(GeneratorTable), typeof(OpenDefaults), typeof(EndpointPolicy),
        typeof(LogArchiveSetting), typeof(LogArchive), typeof(AuditLog)];
    /// <summary>主库初始基线，后续变更按版本迁移。</summary>
    public IReadOnlyList<Type> MainTables { get; } = [typeof(Tenant), .. BusinessTables];

    /// <summary>按物理库列出基线及后续增加的模型。</summary>
    public IEnumerable<Type> ExpectedTables(bool main) => main
        ? [.. MainTables, typeof(SchemaMigration), typeof(OutboxMessage), typeof(NotificationRule),
            typeof(TenantPackage), typeof(TenantFeatureGrant), typeof(TenantFeatureGrantHistory),
            typeof(ExpiryPlan), typeof(ExpiryDelivery), .. WaveOne, typeof(LockHistory), typeof(NoticeRead), typeof(InstancePulse), .. OpenTables, .. OaTables, typeof(OaComment), typeof(OaDelivery)]
        : [.. BusinessTables, typeof(SchemaMigration), typeof(OutboxMessage), typeof(NotificationRule), .. WaveOne, typeof(LockHistory), typeof(NoticeRead), .. OpenTables, .. OaTables, typeof(OaComment), typeof(OaDelivery)];
    private static readonly Type[] OaTables = [typeof(OaDefinition), typeof(OaVersion), typeof(OaNode), typeof(OaInstance),
        typeof(OaTask), typeof(OaRecord), typeof(OaCc), typeof(OaDelegate)];
    private static readonly Type[] OpenTables = [typeof(ApplicationKey), typeof(OpenRequest), typeof(OpenCallItem)];

    private static readonly Type[] WaveOne = [typeof(UserPosition), typeof(AccountChallenge)];
    private sealed record Step(string Version, string Name, string Definition, Action<Store> Run) : ISchemaMigration
    {
        public void Apply(Store store) => Run(store);
    }

    /// <summary>主库含全局与业务表，独立租户仅初始化业务表。</summary>
    public SchemaMigrationRunner For(Store store)
    {
        var models = store.TenantId == 0 ? MainTables.ToArray() : BusinessTables;
        var steps = new List<ISchemaMigration>
        {
            new Step("20261216_001", "Baseline", string.Join(",", models.Select(t => t.Name)), db =>
            {
                var missing = models.Where(type => !db.Db.DbMaintenance.IsAnyTable(
                    db.Db.EntityMaintenance.GetEntityInfo(type).DbTableName, false)).ToArray();
                if (missing.Length != 0) db.InitializeModels(missing);
            }),
            new Step("20261216_002", "Actor types", "created_by_type,updated_by_type:varchar(16):USER", db =>
                db.InitializeModels(models))
        };
        steps.Add(new Step("20261216_003", "Event outbox", "sys_event_outbox:tenant,type,payload,created,dead,attempts",
            db => db.InitializeModels([typeof(OutboxMessage)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_004", "Task history", "sys_scheduled_task_log:duration_ms int,task_id,started_at DESC",
                db => db.InitializeModels([typeof(ScheduledTaskLog)])));
        steps.Add(new Step("20261216_005", "Protected signing keys", "sys_open_api_app.app_secret_encrypted:varchar(512) null",
            db => db.InitializeModels([typeof(OpenApiApp)])));
        steps.Add(new Step("20261216_006", "Notification rules", "sys_notification_rule:v1;sys_notification:next_attempt_at,reminder_date,reminder_count,last_result,requires_attention",
            db => db.InitializeModels([typeof(NotificationRule), typeof(Notification)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_007", "Tenant features and operations", "packages,grants,history,archive,storage.tenant_id:v1",
                db =>
                {
                    db.InitializeModels([typeof(TenantPackage), typeof(TenantFeatureGrant), typeof(TenantFeatureGrantHistory),
                        typeof(LogArchiveSetting), typeof(StorageConfig)]);

                }));
        steps.Add(new Step("20261216_008", "Login policy and notice files", "sys_user.failed_login_count,locked_until;sys_notice.attachment_file_ids",
            db => db.InitializeModels([typeof(User), typeof(Notice)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_009", "Log archive", "sys_log_archive:v1",
                db => db.InitializeModels([typeof(LogArchive)])));
        steps.Add(new Step("20261216_011", "Organization and account workflows", "scoped menus,positions,contacts,challenge,owners:v1", db =>
            db.InitializeModels([.. WaveOne, typeof(Organization), typeof(RoleMenu), typeof(Notice), typeof(FileObject), typeof(User)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_012", "Expiry reminders", "reminder plan:v1", db =>
                db.InitializeModels([typeof(Tenant), typeof(ExpiryPlan), typeof(ExpiryDelivery), typeof(StorageConfig)])));
        steps.Add(new Step("20261216_013", "Tenant policies", "account waits,preferences,lock history,notice snapshots:v1",
            db => db.InitializeModels([typeof(LockHistory), typeof(User), typeof(Notice)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_014", "Localization and dictionaries", "language defaults,interface packs,tenant languages,dict owner:v1", db =>
            {
                db.InitializeModels([typeof(Language), typeof(InterfacePack), typeof(Tenant), typeof(DictType)]);
            }));
        steps.Add(new Step("20261216_015", "File ownership, recycling and notice reading", "file activity,preview,notice reads:v1",
            db => db.InitializeModels([typeof(FileObject), typeof(NoticeRead), typeof(Notice)])));
        steps.Add(new Step("20261216_016", "Published print bindings", "binding,retired,page:v1",
            db => db.InitializeModels([typeof(PrintTemplate), typeof(PrintTemplateVersion)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_017", "Dataset grants", "explicit dataset grants:v1",
                db => db.InitializeModels([typeof(ReportDataset)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261216_018", "Audit, scheduler and generator", "archive sources,instance pulses,task replay,codegen:v1",
                db => db.InitializeModels([typeof(InstancePulse), typeof(GeneratorTable), typeof(AuditLog), typeof(LogArchive),
                    typeof(LogArchiveSetting), typeof(ScheduledTask), typeof(ScheduledTaskLog)])));
        steps.Add(new Step("20261216_019", "Open API governance", "keys,grants,calls,attempts,idempotency:v1", db =>
        {
            db.InitializeModels([.. OpenTables, typeof(OpenApiApp), typeof(OpenApiCallLog)]);
            if (store.TenantId == 0) db.InitializeModels([typeof(OpenDefaults), typeof(EndpointPolicy)]);
        }));
        steps.Add(new Step("20261222_001", "Account directory fields",
            "sys_user:job_num(32),manager_user_id?,join_date?,sort_no,remark(500)",
            db => db.InitializeModels([typeof(User)])));
        steps.Add(new Step("20261223_001", "Audit client metadata",
            "sys_audit_log:browser?,operating_system?,ip_region?,is_intranet?",
            db => db.InitializeModels([typeof(AuditLog)])));
        if (store.TenantId == 0)
            steps.Add(new Step("20261223_002", "Tenant login background",
                "sys_tenant:login_background(512)?", db => db.InitializeModels([typeof(Tenant)])));
        // 一次性升级物理库内原有的内置参数，避免既有租户在读取品牌时因旧值失效而无法登录。
        steps.Add(new Step("20261223_003", "Upgrade built-in captcha mode",
            "sys_parameter:captcha.mode LOCAL -> SLIDE", db =>
            {
                var mode = ParameterSeed.InitialCaptchaMode;
                db.Db.Updateable<Parameter>().SetColumns(p => new Parameter { DefaultValue = mode, Version = p.Version + 1 })
                    .Where(p => p.BuiltIn && p.Code == "captcha.mode" && p.DefaultValue == "LOCAL").ExecuteCommand();
            }));
        steps.Add(new Step("20261224_001", "Workspace preferences and menu tabs",
            "sys_user_preference:layout_mode?,dark_sidebar?,tab_style?,content_width?,table_density?;sys_menu:keep_alive,affix_tab", db =>
            {
                db.InitializeModels([typeof(UserPreference), typeof(Menu)]);
                db.Db.Updateable<Menu>().SetColumns(m => new Menu { KeepAlive = true, AffixTab = true })
                    .Where(m => m.BuiltIn && m.Code == "home" && m.RoutePath == "/home").ExecuteCommand();
            }));
        steps.Add(new Step("20261226_001", "Tenant approval processes and published forms",
            "sys_form_schema:published_schema_json?;oa_process:def,version,node,instance,task,record,cc,delegate:v1",
            db => db.InitializeModels([typeof(FormSchema), .. OaTables])));
        steps.Add(new Step("20261226_002", "Approval orchestration, evidence and signed callbacks",
            "oa_process:bindings,children,sla,pool,evidence,recipients,comment,delivery:v2", db =>
            {
                db.InitializeModels([typeof(OaDefinition), typeof(OaVersion), typeof(OaInstance), typeof(OaTask),
                    typeof(OaRecord), typeof(OaCc), typeof(OaComment), typeof(OaDelivery)]);
                // 一期所有非空 form_id 都指向已绑定的动态表单。迁移作用于整个物理库。
                db.Db.Updateable<OaDefinition>().SetColumns(d => d.BindingMode == "FORM_SCHEMA")
                    .Where(d => d.BindingMode == null && d.FormId != null).ExecuteCommand();
                db.Db.Updateable<OaVersion>().SetColumns(v => v.BindingMode == "FORM_SCHEMA")
                    .Where(v => v.BindingMode == null && v.FormId != null).ExecuteCommand();
                db.Db.Updateable<OaInstance>().SetColumns(i => i.BindingMode == "FORM_SCHEMA")
                    .Where(i => i.BindingMode == null && i.FormId != null).ExecuteCommand();
            }));
        steps.Add(new Step("20261227_001", "Arithmetic captcha default",
            "sys_parameter:captcha.mode untouched built-in SLIDE -> ARITHMETIC", db =>
            {
                // 旧 LOCAL 升级只递增版本，未改审计信息。保留管理员主动选择的滑块及其他模式。
                var previous = db.Rows<SchemaMigration>().Single(m => m.Version == "20261223_003").AppliedAt;
                var mode = ParameterSeed.InitialCaptchaMode;
                db.Db.Updateable<Parameter>()
                    .SetColumns(p => new Parameter { DefaultValue = mode, Version = p.Version + 1 })
                    .Where(p => p.BuiltIn && !p.IsDeleted && p.Code == "captcha.mode" && p.DefaultValue == "SLIDE" &&
                        (p.Version == 0 || (p.Version == 1 && p.CreatedAt < previous && p.UpdatedAt == p.CreatedAt &&
                            p.UpdatedBy == p.CreatedBy && p.UpdatedByType == p.CreatedByType)))
                    .ExecuteCommand();
            }));
        steps.Add(new Step("20261229_001", "Independent approval serial numbers",
            "oa_process_instance.serial_no:OA-id to Shanghai date and random suffix;sys_notification:OA summary prefix",
            ApprovalSerialUpgrade.Apply));
        steps.Add(new Step("20261229_002", "Built-in interface text baseline",
            "sys_interface_pack.seed_snapshot:nullable longtext", db => db.InitializeModels([typeof(InterfacePack)])));
        return new(steps);
    }
}
