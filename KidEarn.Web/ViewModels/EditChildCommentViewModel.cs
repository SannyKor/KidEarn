using System.ComponentModel.DataAnnotations;

namespace KidEarn.Web.ViewModels
{
    public class EditChildCommentViewModel
    {
        [Required]
        public int GradeId { get; set; }

        // Контекстні поля лише для відображення інформації у формі (Read-Only)
        public string SubjectName { get; set; } = string.Empty;
        public int GradeValue { get; set; }
        public DateOnly DateReceived { get; set; }
        public string? ParentComment { get; set; }

        // Єдине поле, яке дитина може змінювати
        [MaxLength(200, ErrorMessage = "Коментар не може перевищувати 200 символів")]
        [Display(Name = "Твій коментар або пояснення до оцінки")]
        public string? ChildComment { get; set; }
    }
}
