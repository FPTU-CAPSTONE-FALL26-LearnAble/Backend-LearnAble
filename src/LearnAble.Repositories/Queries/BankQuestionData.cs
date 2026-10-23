using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public record BankQuestionData(Question Question, List<QuestionOption> Options, QuestionAudio? Audio, List<QuestionOptionAudio> OptionAudios);
