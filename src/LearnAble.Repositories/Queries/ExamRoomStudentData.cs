using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Queries;
public sealed record ExamRoomStudentData(ExamEnrollment Enrollment, StudentExamSheet? Sheet);
