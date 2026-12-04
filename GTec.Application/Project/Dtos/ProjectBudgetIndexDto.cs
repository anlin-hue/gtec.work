namespace GTec.Application.Project.Dtos
{
    public class ProjectBudgetIndexDto
    {
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public IReadOnlyList<ProjectBudgetListItemDto> Budgets { get; set; } = new List<ProjectBudgetListItemDto>();
    }
}
