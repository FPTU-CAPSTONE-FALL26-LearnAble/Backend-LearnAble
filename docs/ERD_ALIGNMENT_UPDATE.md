# Profile keys, accessibility preferences, essay metadata and indexing status

This update implements the fields requested on 23 October 2026. It does not add
RAG, OCR/TTS workers, exam attempt/answer tables, or LecturerProfile.MajorId.

## Profile primary keys and API identifiers

Both STUDENT_PROFILE and LECTURER_PROFILE now use **user_id as their primary key**.
The existing foreign keys to APP_USER remain, including the role discriminator
columns used by their composite role FK. StudentProfileId/LecturerProfileId are
removed from entities, API responses and physical tables. Existing profile rows,
UserId, academic data, and lecturer details are preserved.

Profile routes keep their URLs, but `{id}` means **UserId** everywhere, including
GET, PUT, DELETE and student enrollment-status updates:

```
GET /api/v1/studentprofiles/{userId}
GET /api/v1/lecturerprofiles/{userId}
```

Profile creation returns `userId` and a Location using that identifier. Frontend
code must stop reading/using studentProfileId and lecturerProfileId. This changes
API identifiers intentionally: old profile IDs no longer resolve. JWT identifiers
already use UserId and do not change for this reason.

## Student preferences

All seven fields are persisted and included in StudentProfile responses. Newly
created profiles use defaults; existing rows receive defaults in the migration.
Academic profile creation/update routes keep their academic responsibilities;
student preferences are edited through a dedicated endpoint for the current
student, using the user ID in JWT rather than an ID supplied in JSON.

| JSON field | PostgreSQL | Default | Validation |
| --- | --- | --- | --- |
| voiceCode | voice_code varchar(100), nullable | null | up to 100 characters; blank input becomes null |
| speechRate | speech_rate numeric(3,2) | 1.00 | 0.50–2.00, at most two decimal places |
| fontSize | font_size smallint | 16 | 12–48 |
| zoomPercent | zoom_percent smallint | 100 | 50–300 |
| contrastTheme | contrast_theme varchar(20) | Default | Default, HighContrast, Light, Dark |
| preferredInputMethod | preferred_input_method varchar(20) | Keyboard | Keyboard, Voice |
| audioFeedbackEnabled | audio_feedback_enabled boolean | true | boolean |

The numeric ranges/defaults are application choices, not types/ranges specified
by the logical ERD. VoiceCode is stored as a preference; this change does not
validate codes against a TTS provider or execute speech generation.

A Student JWT can call:

```
GET /api/v1/studentprofiles/me/preferences
PUT /api/v1/studentprofiles/me/preferences
```

PUT body example:

```json
{
  "voiceCode": "vi-VN-HoaiMyNeural",
  "speechRate": 1.25,
  "fontSize": 24,
  "zoomPercent": 150,
  "contrastTheme": "HighContrast",
  "preferredInputMethod": "Voice",
  "audioFeedbackEnabled": false
}
```

PUT replaces the preference representation: omitted properties receive the
request model defaults. It does not update MajorId, CurriculumId, CurrentSemester
or enrollment status. A `userId` supplied in JSON cannot select another student.
Lecturer/Admin cannot use this student self-service route. Existing administrator
academic profile routes retain their role requirements. Missing profile returns
404; invalid values return 400; update returns the normal ApiResponse with message
`Student preferences updated successfully`.

Creating StudentProfile now also verifies that CurriculumId belongs to the
selected MajorId, in addition to existing university and Student-role checks.

## Essay question fields

Create/update question APIs accept and read responses expose:

- referenceAnswer: nullable text, up to 100000 characters;
- gradingCriteria: nullable text, up to 100000 characters;
- maxWords: nullable positive integer.

These fields may be provided only for QuestionType=Essay. Existing Single,
Multiple and Essay enum values are unchanged. Changing an Essay to Single or
Multiple with the three fields omitted clears them. Providing essay fields on a
non-Essay request returns 400. The previous requirement to remove existing
options before changing a choice question into Essay remains in force.

Lecturer, Examiner and Admin responses can contain referenceAnswer and
gradingCriteria. Student responses set these two fields to null; maxWords stays
visible. This applies to detail and list/field-shaped responses. This change does
not create a student-answer table or enforce a word limit during an exam: that
requires the later exam/answer module.

## Learning material indexing metadata

`is_indexed` is replaced by `indexing_status`, stored as a string using these C#
enum names: **Pending, Processing, Completed, Failed**. The API returns
`indexingStatus` instead of `isIndexed`.

The migration maps old true to Completed and false to Pending for every row,
including edited seed data and custom materials. False cannot identify whether a
previous job was running or failed, so neither state is inferred.

`processing_error` is nullable text and appears as `processingError` in manager
responses. Student/Examiner responses return null for internal errors. The title/
description update model does not accept state/error fields: these remain owned
by server processing. No RAG/indexing pipeline is started by this change.

New/changed/repaired file uploads reset IndexingStatus to Pending and
ProcessingError to null, alongside the existing OCR/TTS reset. An identical PUT
replay that does not modify the file leaves its metadata/status unchanged.

## Role columns retained

This patch **retains**:

- student_profile.user_role;
- lecturer_profile.user_role;
- question.creator_role;
- learning_material.uploader_role.

They still participate in foreign keys to APP_USER(user_id,role). The attempted
combined change that would remove them was rejected by automatic approval review
because deletion of these fields was not explicitly confirmed and the large
change had not yet been validated. The safe alternative implemented here keeps
these existing constraints while completing the explicitly requested changes.

If their removal is confirmed later, the concrete follow-up is to replace these
four composite foreign keys with UserId-based foreign keys, remove the role
columns/DTO properties, preserve Student/Lecturer/authorized-uploader checks in
services, and define/test what happens when an account's role changes while it
still has a profile, questions or materials. No such removal is included here.

## Migration and rollout

Migration: `20261023030725_AlignProfilesEssayAndIndexingWithErd`.
It updates the existing tables in place and intentionally removes old profile ID
columns and is_indexed. EF's scaffolded profile DeleteData/InsertData operations
were removed so user-edited seed values and custom rows are not replaced.

Before applying to a real database, retain a backup if original profile IDs or
removed-column data are needed for rollback. Stop the old backend during the
schema/application transition and deploy the frontend changes for profile IDs
and indexingStatus together. Confirm DB_HOST/DB_NAME select the intended DB.
From the repository root with the usual DB_* environment variables configured:

```bash
dotnet ef database update --project src/LearnAble.Repositories --startup-project src/LearnAble.API
```

Do not scaffold another migration. Run this update before starting the new
backend. Existing S3/AWS configuration and antiword requirements remain the same.

Down reconstructs valid standalone profile IDs (original known seed IDs, UserId
for custom profiles) and maps indexingStatus=Completed back to true. It cannot
recover custom profile IDs that Up dropped, preferences/essay fields written
after migration, or the distinction between Pending/Processing/Failed in the old
boolean. Use a database backup for exact recovery of removed data/identifiers.

## Validation

- 261 tests passed, including both shared keys, preference defaults/validation and
  self-only editing, essay validation/redaction and material status/error reset.
- Migration tested on an isolated local PostgreSQL copy with customized seed
  values and additional custom profiles/materials: 12 students, 12 lecturers,
  31 materials. All original row fields and correct indexing conversions retained.
- PostgreSQL constraints checked: profile PK uniqueness, preference ranges,
  essay-only fields and the retained role foreign key.
- Up, Down and Up again tested without losing original profile/material fields. Exact custom
  legacy profile IDs have the documented downgrade limitation.
- No changes were applied to Neon or the original local application database.
