namespace GTec.Application.Common.Authorization
{
    /// <summary>
    /// 專案子資料可見範圍。權限聯集時採最高範圍：All &gt; Project &gt; Own &gt; None。
    /// </summary>
    public enum ProjectDataScope
    {
        None = 0,
        Own = 1,
        Project = 2,
        All = 3
    }

    /// <summary>
    /// Web 授權層計算後傳入 Application / Infrastructure 查詢層的資料範圍。
    /// </summary>
    public sealed class ProjectDataAccessContext
    {
        public string UserId { get; init; } = string.Empty;
        public int? EmployeeId { get; init; }
        public bool HasGlobalAccess { get; init; }
        /// <summary>
        /// 僅供請採購資料範圍使用：是否可查看其他使用者尚未送出的草稿。
        /// SYSTEM_ADMINISTRATOR 為 true；採購人員為 false。
        /// </summary>
        public bool CanViewOtherUsersDrafts { get; init; }
        /// <summary>
        /// 僅供請採購資料範圍使用：是否具有本人請購資料範圍。
        /// 未取得 Scope.Own 且非 SubmittedAll / SYSTEM_ADMINISTRATOR 時，不回傳任何請購資料。
        /// </summary>
        public bool CanViewOwnRecords { get; init; }
        public IReadOnlyDictionary<int, ProjectDataScope> ProjectScopes { get; init; }
            = new Dictionary<int, ProjectDataScope>();

        public ProjectDataScope GetScope(int projectId)
        {
            if (HasGlobalAccess)
            {
                return ProjectDataScope.All;
            }

            return ProjectScopes.TryGetValue(projectId, out var scope)
                ? scope
                : ProjectDataScope.None;
        }

        public IReadOnlyList<int> ProjectScopeProjectIds => ProjectScopes
            .Where(x => x.Value >= ProjectDataScope.Project)
            .Select(x => x.Key)
            .Distinct()
            .ToArray();

        public IReadOnlyList<int> OwnScopeProjectIds => ProjectScopes
            .Where(x => x.Value == ProjectDataScope.Own)
            .Select(x => x.Key)
            .Distinct()
            .ToArray();

        public bool HasAnyAccess => HasGlobalAccess || ProjectScopes.Any(x => x.Value != ProjectDataScope.None);
    }
}
