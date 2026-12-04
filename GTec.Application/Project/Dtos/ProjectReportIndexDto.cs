namespace GTec.Application.Project.Dtos
{
    public class ProjectReportIndexDto
    {
        public ProjectDto Project { get; set; } = new ProjectDto();
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
    }
}
