namespace KidEarn.Web.ViewModels
{
    public class GradeItemViewModel
    {
        public int Id { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public int Value { get; set; }
        public DateOnly DateReceived { get; set; }
        public string? ParentComment { get; set; }
        public string? ChildComment { get; set; }
    }
}
