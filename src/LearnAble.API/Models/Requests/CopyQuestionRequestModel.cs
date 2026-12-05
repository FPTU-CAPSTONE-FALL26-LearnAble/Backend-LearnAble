using System.ComponentModel.DataAnnotations;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class CopyQuestionRequestModel
{
    [Required] public QuestionPurpose? TargetPurpose { get; set; }
}
