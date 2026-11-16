# Detailed Design — Accessible Learning Materials

Diagrams: [`accessible-learning-materials-design.drawio`](accessible-learning-materials-design.drawio). It contains 2 class diagrams (CD-1, CD-2) and 5 sequence diagrams (SD-1 to SD-5).
This design matches the current backend code (`LearnAble.API`, `LearnAble.Services`, `LearnAble.Repositories`).

## 1. Feature overview

Lecturers and admins upload learning materials (PDF / DOC / DOCX) under a topic, edit them, publish and archive them.
Students see only **published** materials of their own university. They open the file through a time-limited link and read it
with their saved **accessibility preferences**: voice, speech rate, font size, zoom, contrast theme, input method and audio feedback.

| ID | Function | Actor | Endpoint (`/api/v1/...`) | Class diagram | Sequence diagram |
|---|---|---|---|---|---|
| F1 | Upload learning material | Lecturer, Admin | `POST learningmaterials` | CD-1 | **SD-1** |
| F2 | Replace material file | Lecturer, Admin | `PUT learningmaterials/{id}/file` | CD-1 | SD-1 (see §4.1) |
| F3 | Update material information | Lecturer, Admin | `PUT learningmaterials/{id}` | CD-1 | **SD-2** |
| F4 | Publish material | Lecturer, Admin | `PATCH learningmaterials/{id}/publish` | CD-1 | SD-2 |
| F5 | Archive material | Lecturer, Admin | `PATCH learningmaterials/{id}/archive` | CD-1 | SD-2 |
| F6 | Delete material | Lecturer, Admin | `DELETE learningmaterials/{id}` | CD-1 | SD-2 (see §4.2) |
| F7 | View / search materials | All roles | `GET learningmaterials` | CD-1 | **SD-3** |
| F8 | View material detail | All roles | `GET learningmaterials/{id}` | CD-1 | SD-3 (see §4.3) |
| F9 | Open material file | All roles | `GET learningmaterials/{id}/file` | CD-1 | **SD-4** |
| F10 | Update accessibility preferences | Student | `PUT studentprofiles/me/preferences` | CD-2 | **SD-5** |
| F11 | View accessibility preferences | Student | `GET studentprofiles/me/preferences` | CD-2 | SD-5 (see §4.4) |

F3, F4 and F5 have the same class and sequence structure, so they share SD-2. F2, F6, F8 and F11 reuse a diagram and only their differences are listed.

## 2. Class diagrams

- **CD-1 · Learning Material management.** The three layers are: API (`LearningMaterialsController`, validator, `HttpMaterialAccessContext`), Services (`ILearningMaterialService` / `LearningMaterialService`, `DocumentUpload`, DTOs, `S3MaterialSettings`) and Repositories (`ILearningMaterialRepository` / `LearningMaterialRepository`, `IMaterialObjectStorage` / `S3ObjectStorage`, `LearningMaterial` entity).
- **CD-2 · Student accessibility preferences.** These classes are `StudentProfilesController`, `IStudentProfileService` / `StudentProfileService`, `StudentPreferencesValidation`, `IStudentProfileRepository` and the `StudentProfile` entity.

Dependencies always point downward (API → Services → Repositories). Services depend on interfaces, and the concrete classes are wired in by scoped dependency injection.

## 3. Class specifications

### 3.1 LearningMaterialsController (API)
`[Authorize]`, route `api/v{version}/learningmaterials`. It turns HTTP requests into service calls and wraps every result in `ApiResponse<T>`.

| No | Method | Description |
|---|---|---|
| 01 | `GetAll(query)` | Lists materials with search, filters (`topicId`, `status`, `materialType`, `ocrStatus`), sorting, paging and optional field selection (`fields`). Returns 200. |
| 02 | `GetById(id)` | Returns one visible material, or 404. |
| 03 | `Create(request, ct)` | `[Lecturer, Admin]`, multipart, limit 21 MB. Reads the user id and role from the JWT, calls `CreateAsync` and returns **201 Created**. |
| 04 | `GetFile(id, ct)` | Returns a presigned download URL with its expiry and sets `Cache-Control: no-store`. |
| 05 | `ReplaceFile(id, request, ct)` | `[Lecturer, Admin]`. Replaces the stored file. Returns 201 if the material had no managed file before, otherwise 200. |
| 06 | `Update(id, request)` | `[Lecturer, Admin]`. Updates the title and description. Returns 200 or 404. |
| 07 | `Publish(id)` / `Archive(id)` | `[Lecturer, Admin]`. Changes the status. Returns 200 or 404. |
| 08 | `Delete(id, ct)` | `[Lecturer, Admin]`. Deletes the material and its file. Returns 200 or 404. |

### 3.2 CreateLearningMaterialRequestModelValidator / UpdateLearningMaterialRequestModelValidator (API)
These are FluentValidation rules that run before the controller action; on failure they return 400 `ApiResponse` "Validation failed".

| No | Rule | Description |
|---|---|---|
| 01 | `TopicId` not empty | The material must belong to a topic. |
| 02 | `File` not null | A file is required when creating a material. |
| 03 | `Title` not empty, at most 250 characters | Applies to both create and update. |

### 3.3 HttpMaterialAccessContext (API) : IMaterialAccessContext (Services)
| No | Member | Description |
|---|---|---|
| 01 | `CanManage : bool` | True when the authenticated user has the **Lecturer** or **Admin** role. Services use it to decide visibility (Draft/Archived materials are visible only to managers) and to hide `ProcessingError` from students. |

### 3.4 ILearningMaterialService / LearningMaterialService (Services)
Business rules for materials. Dependencies: `ILearningMaterialRepository`, `IMaterialObjectStorage`, `S3MaterialSettings`, `IMaterialAccessContext`, `ILogger`.

| No | Method | Description |
|---|---|---|
| 01 | `GetAllAsync(queryParameters)` | Builds a `LearningMaterialFilter` and loads a page with `GetPageAsync(filter, CanManage)`. Returns `PagedResult<LearningMaterialDto>`. |
| 02 | `GetByIdAsync(id)` | Loads with `GetVisibleAsync(id, CanManage)` and maps the result to a DTO. Returns null if the material is not visible. |
| 03 | `CreateAsync(request, fileName, data, ct)` | `RequireManager()`. Checks that the uploader role is Lecturer or Admin. Resolves the topic's university, which must exist (404 otherwise). Reads the file with `DocumentUpload.ReadAsync`, rejects duplicates, then `StoreAsync(isNew: true)`. Returns `LearningMaterialDto`. |
| 04 | `ReplaceFileAsync(id, fileName, data, ct)` | `RequireManager()`. Loads the visible material, reads and deduplicates the new file. If the hash, file name and S3 object are all unchanged it returns without changes (idempotent). Otherwise `StoreAsync(isNew: false)`. Returns `MaterialFileResult(dto, created)`. |
| 05 | `GetFileAsync(id, ct)` | Loads the visible material. 409 if it has no managed S3 file; 404 if the object is missing. Returns a presigned GET URL valid for **10 minutes**. |
| 06 | `UpdateAsync(id, request)` | `RequireManager()`. Sets the title and description, a new `Revision` and `UpdatedAt`, then `SaveMetadataAsync`. |
| 07 | `PublishAsync(id)` / `ArchiveAsync(id)` | `SetStatusAsync(id, Published / Archived)`. |
| 08 | `DeleteAsync(id, ct)` | `RequireManager()`. Deletes the S3 object first (a missing object counts as success), then removes the row. On a concurrency failure it raises `MaterialConflictException` (409). |
| 09 | `RequireManager()` *(private)* | Throws `InvalidRequestException` (400) if `CanManage` is false. |
| 10 | `CheckDuplicateAsync(material, upload, ct)` *(private)* | Rejects a file whose file hash or text hash already exists in the same university (409). |
| 11 | `StoreAsync(material, upload, isNew, ct)` *(private)* | Uploads to `material/{universityId}/{materialId}/{guid}{ext}` and sets the file metadata. Resets `OcrStatus` and `IndexingStatus` to Pending, `IsTtsReady` to false and `ProcessingError` to null. **A published material goes back to Draft.** Saves the row. If saving fails it deletes the new object and raises 409. If saving succeeds it deletes the old object. |
| 12 | `SetStatusAsync(id, status)` *(private)* | Loads the visible material, sets the status, `Revision` and `UpdatedAt`, then saves. |
| 13 | `SaveMetadataAsync(material)` *(private)* | Saves; turns a concurrency conflict into `MaterialConflictException` (409). |
| 14 | `CleanupAsync(bucket, key)` *(private)* | Best-effort S3 delete; logs only the bucket and key, never credentials or signed URLs. |
| 15 | `MapToDto(material)` *(private)* | Maps the entity to `LearningMaterialDto`. `ProcessingError` is included only when `CanManage` is true. |

### 3.5 DocumentUpload (Services, record)
| No | Member | Description |
|---|---|---|
| 01 | `ReadAsync(fileName, input, ct)` *(static)* | Accepts only `.pdf`, `.doc` and `.docx` files with a valid name (at most 255 characters, no control characters) and size **≤ 20 MB**. Extracts text: PdfPig for PDF (not encrypted, 1–1000 pages), OpenXML for DOCX, and the `antiword` process for DOC. Normalizes the text and computes the SHA-256 `FileHash` and `TextHash`. An invalid file gives 400; if antiword is missing it gives 503. |
| 02 | `Bytes, FileName, Extension, MimeType, Type, FileHash, TextHash, PageCount` | The parsed result used by `StoreAsync`. |

### 3.6 DTOs and settings (Services)
| Class | Description |
|---|---|
| `CreateLearningMaterialRequest(TopicId, Title, Description, UploadedBy, UploaderRole)` | Input to `CreateAsync`. The uploader values come from the JWT, not from the client. |
| `UpdateLearningMaterialRequest(Title, Description)` | Input to `UpdateAsync`. Clients cannot change processing or status fields through it. |
| `LearningMaterialQueryParameters` | Search and filter values, `SortBy` (default `-UploadedAt`), `PageNumber ≥ 1` and `PageSize` 1–100 (default 10). |
| `LearningMaterialDto` | Read model returned to the API, including the accessibility statuses `OcrStatus`, `IsTtsReady` and `IndexingStatus`. |
| `MaterialFileLink(Url, ExpiresAt)` / `MaterialFileResult(Material, Created)` | Results of `GetFileAsync` and `ReplaceFileAsync`. |
| `S3MaterialSettings(BucketName, KeyPrefix)` | Read from `AWS_S3_BUCKET` and `AWS_S3_MATERIAL_PREFIX` (default `material`). |

### 3.7 ILearningMaterialRepository / LearningMaterialRepository (Repositories)
Extends `GenericRepository<LearningMaterial>`, which provides `AddAsync`, `Update`, `Remove`, `Detach` and `SaveChangesAsync`. The global tenancy filter in `LearnAbleDbContext` restricts every query to the caller's university.

| No | Method | Description |
|---|---|---|
| 01 | `GetPageAsync(filter, canManage, ct)` | Applies `canManage OR Status = Published`, title search, filters and sorting (`title`, `filesizebytes`, default `uploadedat`, with `-` for descending), then stable paging. Returns `Page<LearningMaterial>`. |
| 02 | `GetVisibleAsync(id, canManage, ct)` | Returns one material if it is visible (`canManage OR Published`), otherwise null. |
| 03 | `GetTopicUniversityAsync(topicId, ct)` | Returns the university of the topic through `Topic → Subject`, or null. |
| 04 | `FindDuplicateAsync(universityId, exceptId, fileHash, textHash, ct)` | Returns the id of another material in the same university with the same file hash or text hash. |

### 3.8 IMaterialObjectStorage / S3ObjectStorage (Repositories)
| No | Method | Description |
|---|---|---|
| 01 | `UploadAsync(bucket, key, data, contentType, ct)` | Puts the object into the private S3 bucket. |
| 02 | `DeleteAsync(bucket, key, ct)` | Deletes the object. |
| 03 | `ExistsAsync(bucket, key, ct)` | Checks with a HEAD request whether the object exists. |
| 04 | `GetReadUrlAsync(bucket, key, expiresAt, ct)` | Creates an HTTPS presigned GET URL. |

Storage failures surface as `ServiceStorageException` and become **503**.

### 3.9 LearningMaterial (entity, table `learning_material`)
| Attribute | Type | Description |
|---|---|---|
| `MaterialId` | Guid | Primary key. |
| `UniversityId` | Guid | Owning university (tenant), taken from the topic. |
| `TopicId` | Guid | FK to `Topic`. |
| `UploadedBy`, `UploaderRole` | Guid, UserRole | Uploader (Lecturer or Admin). |
| `Title`, `Description` | string, string? | Metadata; the title has at most 250 characters. |
| `MaterialType` | MaterialType | `PDF`, `DOC` or `DOCX` for uploads (`IMAGE`, `TEXT` and `AUDIO` are reserved). |
| `Bucket`, `ObjectKey` | string? | S3 location. |
| `FileSha256`, `TextSha256` | string? | Hashes used for duplicate detection. |
| `FileName`, `MimeType`, `FileSizeBytes`, `PageCount` | — | File metadata. |
| `OcrStatus`, `OcrText` | OcrStatus, string? | OCR processing: `Pending`, `Processing`, `Done`, `Failed` or `NotRequired`. |
| `IsTtsReady` | bool | True when text-to-speech audio is ready. |
| `IndexingStatus`, `ProcessingError` | IndexingStatus, string? | Indexing for the AI assistant, and an error message visible only to managers. |
| `Status` | MaterialStatus | `Draft` (default), `Published` or `Archived`. |
| `Revision`, `UploadedAt`, `UpdatedAt` | Guid, DateTimeOffset | Concurrency token and timestamps. |

### 3.10 StudentProfilesController (API) — preference endpoints
| No | Method | Description |
|---|---|---|
| 01 | `GetMyPreferences()` | `[Student]`. Reads the user id from the JWT and returns `StudentPreferencesResponseModel`, or 404. |
| 02 | `UpdateMyPreferences(request)` | `[Student]`. A student can edit only their own preferences; no id is accepted from the client. Returns 200 or 404. |

### 3.11 IStudentProfileService / StudentProfileService (Services) — preference methods
| No | Method | Description |
|---|---|---|
| 01 | `GetPreferencesAsync(userId)` | Loads the `StudentProfile` and returns `StudentPreferencesDto`, or null. |
| 02 | `UpdatePreferencesAsync(userId, request)` | Validates with `StudentPreferencesValidation.Validate`, loads the profile, trims `VoiceCode` (empty becomes null), copies all preference fields, sets `UpdatedAt` and saves. Returns false if the profile is not found. |

### 3.12 StudentPreferencesValidation (Services, static)
| No | Rule | Description |
|---|---|---|
| 01 | `VoiceCode` | At most 100 characters (optional). |
| 02 | `SpeechRate` | 0.50–2.00, at most 2 decimal places. |
| 03 | `FontSize` | 12–48. |
| 04 | `ZoomPercent` | 50–300. |
| 05 | `ContrastTheme`, `PreferredInputMethod` | Must be defined enum values. |

If any rule fails it throws `InvalidRequestException` (400).

### 3.13 StudentProfile (entity) — accessibility attributes
| Attribute | Type | Default | Description |
|---|---|---|---|
| `VoiceCode` | string? | null | Preferred TTS voice. |
| `SpeechRate` | decimal | 1.0 | Speech speed. |
| `FontSize` | short | 16 | Reading font size. |
| `ZoomPercent` | short | 100 | UI zoom. |
| `ContrastTheme` | ContrastTheme | Default | `Default`, `HighContrast`, `Light` or `Dark`. |
| `PreferredInputMethod` | PreferredInputMethod | Keyboard | `Keyboard` or `Voice`. |
| `AudioFeedbackEnabled` | bool | true | Audio cues on actions. |

## 4. Sequence diagrams

| ID | Flow | Main path |
|---|---|---|
| **SD-1** | Upload learning material (F1) | Client → Controller (JWT, role, validation) → Service checks the topic's university → `DocumentUpload` parses and hashes the file → duplicate check → upload to S3 → INSERT (Draft, statuses Pending) → **201**. |
| **SD-2** | Update / Publish / Archive (F3–F5) | Service `RequireManager` → `GetVisibleAsync` → apply the change, new `Revision` → UPDATE → **200**; not found → 404; concurrency conflict → 409. |
| **SD-3** | View / search materials (F7) | Service asks `CanManage` → `GetPageAsync` (university filter, plus Published-only for students) → map to DTO (error text hidden from students) → **200** paged result. |
| **SD-4** | Open material file (F9) | `GetVisibleAsync` → `ExistsAsync` → `GetReadUrlAsync` (10 min) → **200** {url, expiresAt} → client downloads directly from S3 and renders it with the accessibility preferences. |
| **SD-5** | Update accessibility preferences (F10) | User id from the token → `Validate` → `GetByIdAsync` → copy the fields → UPDATE → **200**; out of range → 400; no profile → 404. |

### 4.1 F2 Replace material file — reuses SD-1
These steps differ from SD-1:
1. The service loads the material with `GetVisibleAsync(id)` instead of `GetTopicUniversityAsync` (404 if not found).
2. After `DocumentUpload.ReadAsync` and the duplicate check: if the file hash, name and S3 object are unchanged, it returns **200** without uploading.
3. `StoreAsync(isNew: false)` updates the row instead of inserting it. **A published material goes back to Draft** and the processing statuses reset to Pending. The old S3 object is deleted after a successful save.
4. The response is **201** if the material had no managed file before, otherwise **200**.

### 4.2 F6 Delete material — reuses SD-2
This differs from SD-2 at the "apply change" step: the service calls `IMaterialObjectStorage.DeleteAsync(bucket, key)` first (a missing object counts as success), then `Remove(material)` + `SaveChangesAsync` (DELETE). A storage failure gives 503 and keeps the row.

### 4.3 F8 View material detail — reuses SD-3
`GET learningmaterials/{id}` → `GetByIdAsync` → `GetVisibleAsync(id, CanManage)` instead of `GetPageAsync`. A non-visible material (Draft/Archived for students, or one from another university) returns **404**.

### 4.4 F11 View accessibility preferences — reuses SD-5
`GET studentprofiles/me/preferences` → `GetPreferencesAsync(userId)` → `GetByIdAsync` → map to `StudentPreferencesDto` → 200, or 404. There is no validation or update step.

## 5. Business rules and error handling

| Rule | Where enforced | Result |
|---|---|---|
| Only Lecturer/Admin can create, edit, publish, archive or delete | `[Authorize(Roles)]` + `RequireManager()` | 403 / 400 |
| Students see only `Published` materials | `GetPageAsync` / `GetVisibleAsync` | Hidden / 404 |
| Data is isolated per university | EF Core global query filter + `SaveChanges` write validation | 404 / 400 |
| Only PDF, DOC and DOCX files, at most 20 MB, valid and unencrypted | `DocumentUpload.ReadAsync` | 400 |
| No duplicate file or text in the same university | `CheckDuplicateAsync` | 409 |
| A new file returns the material to Draft and resets processing | `StoreAsync` | — |
| Concurrent edits | EF concurrency token → `MaterialConflictException` | 409 |
| S3 or document parser unavailable | `ServiceStorageException` / `DocumentParserUnavailableException` | 503 |
| Preference values within range | `StudentPreferencesValidation` | 400 |
| Students edit only their own preferences | User id taken from the JWT, `[Authorize(Roles = "Student")]` | — |

Every error response uses `ApiResponse<T>.Fail(message)` and never exposes internal exception details (`ExceptionHandlingMiddleware`).

## 6. Not yet implemented (planned)

The processing pipeline that sets `OcrStatus`, `OcrText`, `IsTtsReady` and `IndexingStatus` (OCR, text-to-speech generation and indexing for the AI study assistant) is **not implemented**. Today these fields only reset to `Pending` / `false` on every upload, and no background job updates them. Its design (for example, calling the AI Inference Service and storing the generated audio in S3) should be added here once the team builds it.
