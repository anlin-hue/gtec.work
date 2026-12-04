namespace GTec.Procurix.Web.Authorization
{
    /// <summary>
    /// 用來將 Action 參數中的業務識別碼安全解析為真正的 ProjectId。
    /// </summary>
    public enum ProjectResourceType
    {
        None = 0,
        Project = 1,
        ProjectMember = 2,
        ProjectProgress = 3,
        ProjectContract = 4,
        ProjectContractChange = 5,
        ProjectContractValuation = 6,
        ProjectContractBilling = 7,
        ProjectBudget = 8,
        ProjectBudgetItem = 9,
        ProjectPhotoAlbum = 10,
        ProjectPhoto = 11,
        ProjectDocumentFile = 12,
        ProjectContractFile = 13,
        IsoRecordDocument = 14,
        PurchaseRequest = 15
    }
}
