using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Queries;

public sealed record BulkExamSchedulingData(List<ExamRoom> Rooms, List<RoomSeat> Seats,
    List<StudentProfile> Students, List<LecturerProfile> Lecturers, List<ExamShift> OverlappingShifts,
    List<ExamEnrollment> StudentReservations, List<InvigilatorAssignment> LecturerReservations);
