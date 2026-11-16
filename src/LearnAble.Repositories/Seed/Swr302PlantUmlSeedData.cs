using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Seed;

// Authored practice material, not an official FPT examination or syllabus copy.
public static class Swr302PlantUmlSeedData
{
    public static readonly Guid TopicId = Guid.Parse("53575230-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Created = new(2026, 11, 16, 0, 0, 0, TimeSpan.Zero);
    public static Topic Topic() => new()
    {
        TopicId = TopicId, SubjectId = SubjectSeedData.GetSeedSubjects().Single(subject => subject.SubjectCode == "SWR302" && subject.UniversityId == SeedIds.Universities[0]).SubjectId,
        TopicCode = "REQ-UML", TopicName = "SWR302 Requirements Modeling with PlantUML",
        Description = "Practice use-case, activity, sequence, state and domain modeling requirements using PlantUML.",
        IsActive = true, CreatedAt = Created, UpdatedAt = Created
    };
    public static IReadOnlyList<Question> Questions() => new Question[]
    {
        new()
        {
            QuestionId = Guid.Parse("56575230-0000-0000-0000-000000000001"), TopicId = TopicId,
            CreatedBy = SeedIds.LecturerUsers[0], CreatorRole = UserRole.Lecturer,
            ExamTypeId = ExamTypeSeedData.DevelopmentFinalId, QuestionType = QuestionType.Essay,
            AnswerFormat = "PlantUml", MaxWords = null, DefaultScore = 5m,
            Difficulty = QuestionDifficulty.Medium, Status = QuestionStatus.Active,
            Content = """
                Use-case requirements for a campus library

                A campus library lets a Student search the catalog, borrow a copy and return a copy. A Librarian records returns. Every borrowing checks membership eligibility and copy availability. Extend the following starter into a use-case diagram. Show the system boundary and mandatory included behavior; put assumptions in notes. Submit complete PlantUML source.

                @startuml
                left to right direction
                actor Student
                rectangle "Campus Library" {
                  usecase "Search catalog" as Search
                }
                Student --> Search
                @enduml
                """,
            ReferenceAnswer = """
                @startuml
                left to right direction
                actor Student
                actor Librarian
                rectangle "Campus Library" {
                  usecase "Search catalog" as Search
                  usecase "Borrow copy" as Borrow
                  usecase "Return copy" as Return
                  usecase "Check membership" as Member
                  usecase "Check availability" as Available
                }
                Student --> Search
                Student --> Borrow
                Student --> Return
                Librarian --> Return
                Borrow .> Member : <<include>>
                Borrow .> Available : <<include>>
                note right of Borrow
                  Borrowing is accepted only for an eligible member
                  and an available copy.
                end note
                @enduml
                """,
            GradingCriteria = "Actors and system boundary: 1 point; use cases: 1; correct associations: 1; mandatory include relationships: 1; assumptions and requirement consistency: 1. Accept semantically equivalent valid models.",
            CreatedAt = Created, UpdatedAt = Created
        },
        new()
        {
            QuestionId = Guid.Parse("56575230-0000-0000-0000-000000000002"), TopicId = TopicId,
            CreatedBy = SeedIds.LecturerUsers[0], CreatorRole = UserRole.Lecturer,
            ExamTypeId = ExamTypeSeedData.DevelopmentFinalId, QuestionType = QuestionType.Essay,
            AnswerFormat = "PlantUml", MaxWords = null, DefaultScore = 5m,
            Difficulty = QuestionDifficulty.Medium, Status = QuestionStatus.Active,
            Content = """
                Activity requirements for course registration

                A student requests course registration. The system rejects a duplicate registration, rejects unmet prerequisites and rejects a full class. Otherwise it records the registration and shows confirmation. Extend this starter with decision branches, guards and an explicit outcome on every path. Submit complete PlantUML source.

                @startuml
                start
                :Receive registration request;
                :Check request;
                stop
                @enduml
                """,
            ReferenceAnswer = """
                @startuml
                start
                :Receive registration request;
                if (Already registered?) then (yes)
                  :Show duplicate registration;
                elseif (Prerequisites satisfied?) then (no)
                  :Show prerequisite rejection;
                elseif (Seat available?) then (no)
                  :Show class full;
                else (yes)
                  :Record registration;
                  :Show confirmation;
                endif
                stop
                @enduml
                """,
            GradingCriteria = "Decisions and guards: 2 points; all rejection outcomes: 1; success occurs only after every check: 1; coherent start/end and flow: 1. Equivalent branching structures are acceptable.",
            CreatedAt = Created, UpdatedAt = Created
        },
        new()
        {
            QuestionId = Guid.Parse("56575230-0000-0000-0000-000000000003"), TopicId = TopicId,
            CreatedBy = SeedIds.LecturerUsers[0], CreatorRole = UserRole.Lecturer,
            ExamTypeId = ExamTypeSeedData.DevelopmentFinalId, QuestionType = QuestionType.Essay,
            AnswerFormat = "PlantUml", MaxWords = null, DefaultScore = 5m,
            Difficulty = QuestionDifficulty.Hard, Status = QuestionStatus.Active,
            Content = """
                Sequence requirements for a reservation payment

                A customer submits a reservation request with a request identifier. The booking service asks the payment gateway for payment. A confirmed booking is created only after approval. A rejection must not create a confirmed booking; a timeout is reported as pending for reconciliation, not as approval. Model the interactions by extending this starter; state the idempotency assumption in a note.

                @startuml
                actor Customer
                participant "Booking UI" as UI
                participant "Booking Service" as Booking
                Customer -> UI : submit reservation(requestId)
                UI -> Booking : reserve(requestId)
                @enduml
                """,
            ReferenceAnswer = """
                @startuml
                actor Customer
                participant "Booking UI" as UI
                participant "Booking Service" as Booking
                participant "Payment Gateway" as Gateway
                Customer -> UI : submit reservation(requestId)
                UI -> Booking : reserve(requestId)
                Booking -> Gateway : pay(requestId)
                alt approved
                  Gateway --> Booking : approved(paymentId)
                  Booking -> Booking : create confirmed booking
                  Booking --> UI : confirmed(bookingId)
                else rejected
                  Gateway --> Booking : rejected
                  Booking --> UI : payment rejected
                else timeout
                  Booking -> Booking : record pending reconciliation
                  Booking --> UI : pending
                end
                UI --> Customer : show outcome
                note over Booking, Gateway
                  requestId is an idempotency key.
                  Repeating a request must not charge twice
                  or create a second confirmed booking.
                end note
                @enduml
                """,
            GradingCriteria = "Participants/messages: 1 point; approved path: 1; rejected path: 1; timeout/pending semantics: 1; idempotency assumption: 1. Do not require an exact textual match to the reference.",
            CreatedAt = Created, UpdatedAt = Created
        },
        new()
        {
            QuestionId = Guid.Parse("56575230-0000-0000-0000-000000000004"), TopicId = TopicId,
            CreatedBy = SeedIds.LecturerUsers[0], CreatorRole = UserRole.Lecturer,
            ExamTypeId = ExamTypeSeedData.DevelopmentFinalId, QuestionType = QuestionType.Essay,
            AnswerFormat = "PlantUml", MaxWords = null, DefaultScore = 5m,
            Difficulty = QuestionDifficulty.Hard, Status = QuestionStatus.Active,
            Content = """
                State requirements for a support ticket

                A ticket starts New, is Assigned to an agent, becomes InProgress and can be Resolved. A resolved ticket is Closed after customer confirmation or after seven days. Before closure and within seven days, the customer can reopen it into InProgress. Closed is final. Replace the incorrect direct transition in the starter with a state model satisfying these rules.

                @startuml
                [*] --> New
                New --> Closed : resolve
                Closed --> [*]
                @enduml
                """,
            ReferenceAnswer = """
                @startuml
                [*] --> New
                New --> Assigned : assign agent
                Assigned --> InProgress : start work
                InProgress --> Resolved : resolve
                Resolved --> InProgress : reopen [within 7 days and not closed]
                Resolved --> Closed : customer confirms
                Resolved --> Closed : after 7 days
                Closed --> [*]
                note right of Closed
                  Closed tickets cannot be reopened.
                end note
                @enduml
                """,
            GradingCriteria = "State set and initial/final states: 1 point; normal lifecycle: 1; confirmation and timeout closure: 1; guarded reopening: 1; no reopening from Closed: 1. Equivalent state names are acceptable when explained.",
            CreatedAt = Created, UpdatedAt = Created
        },
        new()
        {
            QuestionId = Guid.Parse("56575230-0000-0000-0000-000000000005"), TopicId = TopicId,
            CreatedBy = SeedIds.LecturerUsers[0], CreatorRole = UserRole.Lecturer,
            ExamTypeId = ExamTypeSeedData.DevelopmentFinalId, QuestionType = QuestionType.Essay,
            AnswerFormat = "PlantUml", MaxWords = null, DefaultScore = 5m,
            Difficulty = QuestionDifficulty.Medium, Status = QuestionStatus.Active,
            Content = """
                Domain requirements for clinic appointments

                A Patient may have many Appointments. Each appointment belongs to exactly one Patient and one Doctor. A Doctor may have many appointments. Each appointment has a start time and a status Requested, Confirmed, Cancelled or Completed. Cancellation is allowed only before the start time. Extend this domain-model starter with associations, multiplicities, appointment attributes and the cancellation rule as a note. Avoid implementation-specific database or HTTP details.

                @startuml
                class Patient
                class Doctor
                class Appointment
                @enduml
                """,
            ReferenceAnswer = """
                @startuml
                class Patient {
                  patientId
                  fullName
                }
                class Doctor {
                  doctorId
                  fullName
                }
                class Appointment {
                  appointmentId
                  startsAt
                  status: AppointmentStatus
                }
                enum AppointmentStatus {
                  Requested
                  Confirmed
                  Cancelled
                  Completed
                }
                Patient "1" -- "0..*" Appointment : books
                Doctor "1" -- "0..*" Appointment : attends
                Appointment --> AppointmentStatus
                note right of Appointment
                  Cancellation is allowed only before startsAt.
                  Each appointment has one patient and one doctor.
                end note
                @enduml
                """,
            GradingCriteria = "Domain concepts: 1 point; patient multiplicities: 1; doctor multiplicities: 1; appointment attributes/statuses: 1; explicit cancellation constraint: 1. Accept alternative domain representations satisfying the same requirements.",
            CreatedAt = Created, UpdatedAt = Created
        },
    }.Select(question =>
    {
        // Raw string line endings follow the checkout OS; keep HasData equal to the existing LF migration values.
        question.Content = question.Content.ReplaceLineEndings("\n");
        question.ReferenceAnswer = question.ReferenceAnswer?.ReplaceLineEndings("\n");
        return question;
    }).ToArray();
}
