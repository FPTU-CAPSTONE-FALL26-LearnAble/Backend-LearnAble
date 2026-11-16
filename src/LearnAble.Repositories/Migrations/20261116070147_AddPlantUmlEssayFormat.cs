using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantUmlEssayFormat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "answer_format",
                table: "question",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Legacy bank essays use Text. Published/attempt JSON snapshots remain untouched.
            migrationBuilder.Sql("UPDATE question SET answer_format = 'Text' WHERE question_type = 'Essay' AND answer_format IS NULL;");

            migrationBuilder.InsertData(
                table: "topic",
                columns: new[] { "topic_id", "created_at", "description", "is_active", "subject_id", "topic_code", "topic_name", "updated_at" },
                values: new object[] { new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Practice use-case, activity, sequence, state and domain modeling requirements using PlantUML.", true, new Guid("aaaaaaaa-0000-0000-0000-000000000018"), "REQ-UML", "SWR302 Requirements Modeling with PlantUML", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "question",
                columns: new[] { "question_id", "answer_format", "content", "created_at", "created_by", "creator_role", "default_score", "difficulty", "exam_type_id", "grading_criteria", "image_revision", "max_words", "question_type", "reference_answer", "status", "topic_id", "updated_at" },
                values: new object[,]
                {
                    { new Guid("56575230-0000-0000-0000-000000000001"), "PlantUml", "Use-case requirements for a campus library\n\nA campus library lets a Student search the catalog, borrow a copy and return a copy. A Librarian records returns. Every borrowing checks membership eligibility and copy availability. Extend the following starter into a use-case diagram. Show the system boundary and mandatory included behavior; put assumptions in notes. Submit complete PlantUML source.\n\n@startuml\nleft to right direction\nactor Student\nrectangle \"Campus Library\" {\n  usecase \"Search catalog\" as Search\n}\nStudent --> Search\n@enduml", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 5m, "Medium", new Guid("b5fe0000-0000-0000-0000-000000000002"), "Actors and system boundary: 1 point; use cases: 1; correct associations: 1; mandatory include relationships: 1; assumptions and requirement consistency: 1. Accept semantically equivalent valid models.", new Guid("00000000-0000-0000-0000-000000000000"), null, "Essay", "@startuml\nleft to right direction\nactor Student\nactor Librarian\nrectangle \"Campus Library\" {\n  usecase \"Search catalog\" as Search\n  usecase \"Borrow copy\" as Borrow\n  usecase \"Return copy\" as Return\n  usecase \"Check membership\" as Member\n  usecase \"Check availability\" as Available\n}\nStudent --> Search\nStudent --> Borrow\nStudent --> Return\nLibrarian --> Return\nBorrow .> Member : <<include>>\nBorrow .> Available : <<include>>\nnote right of Borrow\n  Borrowing is accepted only for an eligible member\n  and an available copy.\nend note\n@enduml", "Active", new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("56575230-0000-0000-0000-000000000002"), "PlantUml", "Activity requirements for course registration\n\nA student requests course registration. The system rejects a duplicate registration, rejects unmet prerequisites and rejects a full class. Otherwise it records the registration and shows confirmation. Extend this starter with decision branches, guards and an explicit outcome on every path. Submit complete PlantUML source.\n\n@startuml\nstart\n:Receive registration request;\n:Check request;\nstop\n@enduml", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 5m, "Medium", new Guid("b5fe0000-0000-0000-0000-000000000002"), "Decisions and guards: 2 points; all rejection outcomes: 1; success occurs only after every check: 1; coherent start/end and flow: 1. Equivalent branching structures are acceptable.", new Guid("00000000-0000-0000-0000-000000000000"), null, "Essay", "@startuml\nstart\n:Receive registration request;\nif (Already registered?) then (yes)\n  :Show duplicate registration;\nelseif (Prerequisites satisfied?) then (no)\n  :Show prerequisite rejection;\nelseif (Seat available?) then (no)\n  :Show class full;\nelse (yes)\n  :Record registration;\n  :Show confirmation;\nendif\nstop\n@enduml", "Active", new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("56575230-0000-0000-0000-000000000003"), "PlantUml", "Sequence requirements for a reservation payment\n\nA customer submits a reservation request with a request identifier. The booking service asks the payment gateway for payment. A confirmed booking is created only after approval. A rejection must not create a confirmed booking; a timeout is reported as pending for reconciliation, not as approval. Model the interactions by extending this starter; state the idempotency assumption in a note.\n\n@startuml\nactor Customer\nparticipant \"Booking UI\" as UI\nparticipant \"Booking Service\" as Booking\nCustomer -> UI : submit reservation(requestId)\nUI -> Booking : reserve(requestId)\n@enduml", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 5m, "Hard", new Guid("b5fe0000-0000-0000-0000-000000000002"), "Participants/messages: 1 point; approved path: 1; rejected path: 1; timeout/pending semantics: 1; idempotency assumption: 1. Do not require an exact textual match to the reference.", new Guid("00000000-0000-0000-0000-000000000000"), null, "Essay", "@startuml\nactor Customer\nparticipant \"Booking UI\" as UI\nparticipant \"Booking Service\" as Booking\nparticipant \"Payment Gateway\" as Gateway\nCustomer -> UI : submit reservation(requestId)\nUI -> Booking : reserve(requestId)\nBooking -> Gateway : pay(requestId)\nalt approved\n  Gateway --> Booking : approved(paymentId)\n  Booking -> Booking : create confirmed booking\n  Booking --> UI : confirmed(bookingId)\nelse rejected\n  Gateway --> Booking : rejected\n  Booking --> UI : payment rejected\nelse timeout\n  Booking -> Booking : record pending reconciliation\n  Booking --> UI : pending\nend\nUI --> Customer : show outcome\nnote over Booking, Gateway\n  requestId is an idempotency key.\n  Repeating a request must not charge twice\n  or create a second confirmed booking.\nend note\n@enduml", "Active", new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("56575230-0000-0000-0000-000000000004"), "PlantUml", "State requirements for a support ticket\n\nA ticket starts New, is Assigned to an agent, becomes InProgress and can be Resolved. A resolved ticket is Closed after customer confirmation or after seven days. Before closure and within seven days, the customer can reopen it into InProgress. Closed is final. Replace the incorrect direct transition in the starter with a state model satisfying these rules.\n\n@startuml\n[*] --> New\nNew --> Closed : resolve\nClosed --> [*]\n@enduml", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 5m, "Hard", new Guid("b5fe0000-0000-0000-0000-000000000002"), "State set and initial/final states: 1 point; normal lifecycle: 1; confirmation and timeout closure: 1; guarded reopening: 1; no reopening from Closed: 1. Equivalent state names are acceptable when explained.", new Guid("00000000-0000-0000-0000-000000000000"), null, "Essay", "@startuml\n[*] --> New\nNew --> Assigned : assign agent\nAssigned --> InProgress : start work\nInProgress --> Resolved : resolve\nResolved --> InProgress : reopen [within 7 days and not closed]\nResolved --> Closed : customer confirms\nResolved --> Closed : after 7 days\nClosed --> [*]\nnote right of Closed\n  Closed tickets cannot be reopened.\nend note\n@enduml", "Active", new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("56575230-0000-0000-0000-000000000005"), "PlantUml", "Domain requirements for clinic appointments\n\nA Patient may have many Appointments. Each appointment belongs to exactly one Patient and one Doctor. A Doctor may have many appointments. Each appointment has a start time and a status Requested, Confirmed, Cancelled or Completed. Cancellation is allowed only before the start time. Extend this domain-model starter with associations, multiplicities, appointment attributes and the cancellation rule as a note. Avoid implementation-specific database or HTTP details.\n\n@startuml\nclass Patient\nclass Doctor\nclass Appointment\n@enduml", new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("22222222-0000-0000-0000-000000000001"), "Lecturer", 5m, "Medium", new Guid("b5fe0000-0000-0000-0000-000000000002"), "Domain concepts: 1 point; patient multiplicities: 1; doctor multiplicities: 1; appointment attributes/statuses: 1; explicit cancellation constraint: 1. Accept alternative domain representations satisfying the same requirements.", new Guid("00000000-0000-0000-0000-000000000000"), null, "Essay", "@startuml\nclass Patient {\n  patientId\n  fullName\n}\nclass Doctor {\n  doctorId\n  fullName\n}\nclass Appointment {\n  appointmentId\n  startsAt\n  status: AppointmentStatus\n}\nenum AppointmentStatus {\n  Requested\n  Confirmed\n  Cancelled\n  Completed\n}\nPatient \"1\" -- \"0..*\" Appointment : books\nDoctor \"1\" -- \"0..*\" Appointment : attends\nAppointment --> AppointmentStatus\nnote right of Appointment\n  Cancellation is allowed only before startsAt.\n  Each appointment has one patient and one doctor.\nend note\n@enduml", "Active", new Guid("53575230-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_question_answer_format",
                table: "question",
                sql: "(answer_format IS NULL OR (question_type = 'Essay' AND answer_format IN ('Text','PlantUml'))) AND (answer_format IS DISTINCT FROM 'PlantUml' OR max_words IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_question_answer_format",
                table: "question");

            migrationBuilder.DeleteData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("56575230-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("56575230-0000-0000-0000-000000000002"));

            migrationBuilder.DeleteData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("56575230-0000-0000-0000-000000000003"));

            migrationBuilder.DeleteData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("56575230-0000-0000-0000-000000000004"));

            migrationBuilder.DeleteData(
                table: "question",
                keyColumn: "question_id",
                keyValue: new Guid("56575230-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "topic",
                keyColumn: "topic_id",
                keyValue: new Guid("53575230-0000-0000-0000-000000000001"));

            migrationBuilder.DropColumn(
                name: "answer_format",
                table: "question");
        }
    }
}
