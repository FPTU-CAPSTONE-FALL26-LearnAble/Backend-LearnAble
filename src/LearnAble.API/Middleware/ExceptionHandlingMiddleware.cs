using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.API.Middleware;
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    public ExceptionHandlingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await ServiceExceptionBoundary.ExecuteAsync(() => _next(context));
        }
        catch (FaceSignInException exception)
        {
            context.Response.StatusCode = exception.StatusCode;
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (PracticeActiveAttemptException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new ApiResponse<PracticeActiveAttemptResponseModel>
            { Success = false, Message = exception.Message, Errors = new() { "ACTIVE_ATTEMPT_EXISTS" }, Data = new(exception.ActiveAttemptId) });
        }
        catch (AccountImportException exception)
        {
            context.Response.StatusCode = exception.Kind switch
            {
                AccountImportErrorKind.Forbidden => 403, AccountImportErrorKind.NotFound => 404,
                AccountImportErrorKind.Conflict => 409, AccountImportErrorKind.PreconditionFailed => 412,
                AccountImportErrorKind.Expired => 410, _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamReportException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamReportError.Forbidden => 403,
                ExamReportError.NotFound => 404,
                ExamReportError.TooLarge => 413,
                _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (LocalTtsException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                LocalTtsError.NotFound => 404, LocalTtsError.Forbidden => 403, LocalTtsError.Conflict => 409,
                LocalTtsError.Unauthenticated => 401, LocalTtsError.RateLimited => 429, _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (UserShortcutException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                UserShortcutError.Forbidden => StatusCodes.Status403Forbidden,
                UserShortcutError.NotFound => StatusCodes.Status404NotFound,
                UserShortcutError.Conflict => StatusCodes.Status409Conflict,
                UserShortcutError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                UserShortcutError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (LearningAssistantException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                AssistantError.Forbidden => 403, AssistantError.NotFound => 404,
                AssistantError.NotReady or AssistantError.Conflict => 409, AssistantError.RateLimited => 429,
                AssistantError.Unavailable => 503, AssistantError.InvalidGeneration => 502, _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (StaffManagementException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                StaffManagementError.NotFound => 404, StaffManagementError.Forbidden => 403,
                StaffManagementError.Conflict => 409, StaffManagementError.PreconditionRequired => 428,
                StaffManagementError.PreconditionFailed => 412, _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (GestureConfigurationException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                GestureConfigurationError.NotFound => 404,
                GestureConfigurationError.Forbidden => 403,
                GestureConfigurationError.Conflict => 409,
                GestureConfigurationError.PreconditionRequired => 428,
                GestureConfigurationError.PreconditionFailed => 412,
                _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (InvigilationAvailabilityException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                InvigilationAvailabilityError.NotFound => 404, InvigilationAvailabilityError.Forbidden => 403,
                InvigilationAvailabilityError.Conflict => 409, InvigilationAvailabilityError.PreconditionRequired => 428,
                InvigilationAvailabilityError.PreconditionFailed => 412, _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamTimeExtensionException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamTimeExtensionError.NotFound => 404,
                ExamTimeExtensionError.Forbidden => 403,
                ExamTimeExtensionError.Conflict => 409,
                ExamTimeExtensionError.PreconditionRequired => 428,
                ExamTimeExtensionError.PreconditionFailed => 412,
                _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (NotificationException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                NotificationError.NotFound => 404,
                NotificationError.Forbidden => 403,
                NotificationError.Conflict => 409,
                NotificationError.PreconditionRequired => 428,
                NotificationError.PreconditionFailed => 412,
                _ => 400
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamShiftAllocationException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new ApiResponse<ExamShiftAllocationPlanResponseModel>
            {
                Success = false,
                Message = exception.Message,
                Data = exception.Plan?.ToResponseModel(),
                Errors = new List<string> { exception.Code }
            });
        }
        catch (ExamInvigilatorImportFileTooLargeException exception)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (BulkExamSchedulingException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new ApiResponse<BulkExamSchedulePlanResponseModel>
            {
                Success = false, Message = exception.Message, Data = exception.Plan?.ToResponseModel(),
                Errors = new List<string> { exception.Code }
            });
        }
        catch (QuestionImageException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                QuestionImageError.NotFound => StatusCodes.Status404NotFound,
                QuestionImageError.Forbidden => StatusCodes.Status403Forbidden,
                QuestionImageError.Conflict => StatusCodes.Status409Conflict,
                QuestionImageError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                QuestionImageError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                QuestionImageError.TooLarge => StatusCodes.Status413PayloadTooLarge,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamIntegrityException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamIntegrityError.NotFound => StatusCodes.Status404NotFound,
                ExamIntegrityError.Forbidden => StatusCodes.Status403Forbidden,
                ExamIntegrityError.Conflict => StatusCodes.Status409Conflict,
                ExamIntegrityError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                ExamIntegrityError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (UniversityContactException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                UniversityContactError.NotFound => StatusCodes.Status404NotFound,
                UniversityContactError.Forbidden => StatusCodes.Status403Forbidden,
                UniversityContactError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                UniversityContactError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamResultException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamResultError.NotFound => StatusCodes.Status404NotFound,
                ExamResultError.Forbidden => StatusCodes.Status403Forbidden,
                ExamResultError.Conflict => StatusCodes.Status409Conflict,
                ExamResultError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                ExamResultError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ServicePersistenceException exception)
        {
            var failure = exception.Failure;
            context.Response.StatusCode = failure switch
            {
                ServicePersistenceFailure.CheckConstraint => StatusCodes.Status400BadRequest,
                ServicePersistenceFailure.Storage => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status409Conflict
            };
            var message = failure switch
            {
                ServicePersistenceFailure.UniqueConstraint => "A value already exists.",
                ServicePersistenceFailure.ForeignKey => "A related resource no longer exists or is still in use.",
                ServicePersistenceFailure.CheckConstraint => "Data violates a database constraint.",
                ServicePersistenceFailure.Concurrency => "Resource changed. Reload and retry.",
                _ => "The database is unavailable. Retry later."
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(message));
        }
        catch (Exception exception)when (exception is DuplicateCodeException or DuplicateEmailException or DuplicateUserCodeException or DuplicateProfileException or DuplicateDisplayOrderException)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (Exception exception)when (exception is TopicNotFoundException or QuestionNotFoundException)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (QuestionImportValidationException exception)
        {
            context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            await context.Response.WriteAsJsonAsync(new ApiResponse<QuestionImportValidationResponseModel>
            {
                Success = false,
                Message = exception.Message,
                Data = exception.Validation.ToResponseModel(),
                Errors = exception.Validation.Errors.Select(error => error.Message).ToList()
            });
        }
        catch (QuestionImportConflictException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamStudentImportFileTooLargeException exception)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (QuestionImportFileTooLargeException exception)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (AccessDeniedException exception)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (InvalidQuestionCreatorException exception)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ExamRoomOperationException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamRoomOperationError.NotFound => StatusCodes.Status404NotFound,
                ExamRoomOperationError.Forbidden => StatusCodes.Status403Forbidden,
                ExamRoomOperationError.Conflict => StatusCodes.Status409Conflict,
                ExamRoomOperationError.AttemptStatusUnavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, exception.Code is null ? null : new List<string> { exception.Code }));
        }
        catch (ExamActivityException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamActivityError.NotFound => StatusCodes.Status404NotFound,
                ExamActivityError.Forbidden => StatusCodes.Status403Forbidden,
                ExamActivityError.Conflict => StatusCodes.Status409Conflict,
                ExamActivityError.Gone => StatusCodes.Status410Gone,
                ExamActivityError.Unavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ProctoringException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ProctoringError.NotFound => StatusCodes.Status404NotFound,
                ProctoringError.Forbidden => StatusCodes.Status403Forbidden,
                ProctoringError.Conflict => StatusCodes.Status409Conflict,
                ProctoringError.Gone => StatusCodes.Status410Gone,
                ProctoringError.Unavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamAttemptException exception)
        {
            // The stable client code is always errors[0]; foreign attempts surface as 404 with no data.
            context.Response.StatusCode = exception.Error switch
            {
                ExamAttemptError.NotFound => StatusCodes.Status404NotFound,
                ExamAttemptError.Forbidden => StatusCodes.Status403Forbidden,
                ExamAttemptError.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, new List<string> { exception.Code }));
        }
        catch (ExamSchedulingException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamSchedulingError.NotFound => StatusCodes.Status404NotFound,
                ExamSchedulingError.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message, exception.Code is null ? null : new List<string> { exception.Code }));
        }
        catch (ExamAuthoringException exception)
        {
            context.Response.StatusCode = exception.Error switch
            {
                ExamError.NotFound => StatusCodes.Status404NotFound,
                ExamError.Conflict => StatusCodes.Status409Conflict,
                ExamError.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
                ExamError.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
                _ => StatusCodes.Status400BadRequest
            };
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ServiceExamPersistenceException exception)
        {
            context.Response.StatusCode = exception.IsConcurrency ? StatusCodes.Status412PreconditionFailed : StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (DocumentParserUnavailableException exception)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (ServiceStorageException exception)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (MaterialConflictException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (AudioConflictException exception)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception.Message));
        }
        catch (Exception exception)when (exception is ServiceUniversityAccessException or EntityNotFoundException or InvalidRequestException)
        {
            context.Response.StatusCode = exception is EntityNotFoundException ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail(exception is EntityNotFoundException ? "Related resource not found in the university." : exception.Message));
        }
        catch (Exception exception) when (context.Request.Path.Value?.Contains("/me/learning-assistant/", StringComparison.OrdinalIgnoreCase) == true &&
            exception is not OperationCanceledException && !context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(ApiResponse<object?>.Fail("The learning assistant is unavailable. Please retry later."));
        }
    }
}
