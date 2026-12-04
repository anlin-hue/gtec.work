namespace GTec.Application.Project
{
    public static class ProjectWorkflowFormTypes
    {
        public const string QuotationAuthorization = "QUOTATION_AUTHORIZATION";
        public const string BidCostAnalysis = "BID_COST_ANALYSIS";
        public const string BidOpeningReport = "BID_OPENING_REPORT";
        public const string BidClosingNotice = "BID_CLOSING_NOTICE";
        // Legacy compatibility: 287 以前將兩種結案文件合併為同一 FormTypeCode。
        public const string BidClosingReport = "BID_CLOSING_REPORT";
        public const string ProjectAuthorization = "PROJECT_AUTHORIZATION";

        public static string GetName(string code) => code switch
        {
            QuotationAuthorization => "報價授權單",
            BidCostAnalysis => "工程投標成本分析表",
            BidOpeningReport => "開標報告",
            BidClosingNotice => "備標結案通知書",
            BidClosingReport => "開標報告／備標結案通知書（舊版）",
            ProjectAuthorization => "專案授權單",
            _ => code
        };

        public static string GetPrefix(string code) => code switch
        {
            QuotationAuthorization => "QA",
            BidCostAnalysis => "BCA",
            BidOpeningReport => "BOR",
            BidClosingNotice => "BCN",
            BidClosingReport => "BCR",
            ProjectAuthorization => "PA",
            _ => "WF"
        };
    }

    public static class ProjectWorkflowFormStatuses
    {
        public const string Draft = "DRAFT";
        public const string ReadyForSubmission = "READY_FOR_SUBMISSION";
        public const string Submitted = "SUBMITTED";
        public const string InReview = "IN_REVIEW";
        public const string Returned = "RETURNED";
        public const string Approved = "APPROVED";
        public const string Void = "VOID";

        public static string GetName(string code) => code switch
        {
            Draft => "草稿",
            ReadyForSubmission => "待送紙本簽核",
            Submitted => "紙本簽核中",
            InReview => "簽核中（舊流程）",
            Returned => "退回",
            Approved => "已核准",
            Void => "已作廢",
            _ => code
        };
    }
}
