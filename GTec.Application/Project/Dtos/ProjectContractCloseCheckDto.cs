namespace GTec.Application.Project.Dtos
{
    public class ProjectContractCloseCheckItemDto
    {
        public string Label { get; set; } = string.Empty;
        public bool IsPassed { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class ProjectContractCloseCheckDto
    {
        public bool IsEligible { get; set; }
        public bool AllPassed => IsEligible && Items.Count > 0 && Items.All(x => x.IsPassed);
        public IReadOnlyList<ProjectContractCloseCheckItemDto> Items { get; set; } = Array.Empty<ProjectContractCloseCheckItemDto>();
    }
}
