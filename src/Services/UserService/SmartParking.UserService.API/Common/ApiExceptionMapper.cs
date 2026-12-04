using System.Collections.Frozen;
using FluentValidation;
using UserService.Application.Common.Models.Exceptions;

namespace UserService.API.Common;

/// <summary>
/// Immutable, exact-runtime-type dispatch. Subclasses need an explicit registration;
/// an unregistered type (including database errors) receives the safe 500 fallback.
/// </summary>
public sealed class ApiExceptionMapper
{
    private readonly FrozenDictionary<Type, Func<Exception, ErrorHandlingResult>> mappings;

    public ApiExceptionMapper(IEnumerable<KeyValuePair<Type, Func<Exception, ErrorHandlingResult>>> registrations)
    {
        var dictionary = new Dictionary<Type, Func<Exception, ErrorHandlingResult>>();
        foreach (var registration in registrations)
        {
            if (!typeof(Exception).IsAssignableFrom(registration.Key))
                throw new ArgumentException("Only exception types can be registered.", nameof(registrations));
            ArgumentNullException.ThrowIfNull(registration.Value);
            if (!dictionary.TryAdd(registration.Key, registration.Value))
                throw new ArgumentException($"Duplicate exception mapping: {registration.Key.Name}.", nameof(registrations));
        }
        mappings = dictionary.ToFrozenDictionary();
    }

    public ErrorHandlingResult Map(Exception exception) =>
        mappings.TryGetValue(exception.GetType(), out var mapping) ? mapping(exception) : Unexpected();

    public static ErrorHandlingResult Unexpected() => new(ApiResponseFactory.Error(
        ApiResponseFactory.InternalErrorCode, "An unexpected error occurred.", StatusCodes.Status500InternalServerError), true);

    public static ApiExceptionMapper CreateDefault()
    {
        // AuthException is a legacy application rejection type. Only known codes
        // have a public translation; its arbitrary Message/StatusCode are not trusted.
        var authenticationErrors = CreateAuthenticationErrors();
        return new(new Dictionary<Type, Func<Exception, ErrorHandlingResult>>
        {
            [typeof(ValidationException)] = exception => new(ApiResponseFactory.ValidationError(
                ((ValidationException)exception).Errors.Select(error => new ApiErrorDetail(error.PropertyName, error.ErrorMessage)))),
            [typeof(AuthException)] = exception => authenticationErrors.TryGetValue(
                (((AuthException)exception).Code, ((AuthException)exception).StatusCode), out var result)
                ? result : Unexpected(),
            [typeof(BadHttpRequestException)] = MapBadRequest,
            // Kestrel 10 still throws this subtype for a streamed request over its limit.
#pragma warning disable CS0618
            [typeof(Microsoft.AspNetCore.Server.Kestrel.Core.BadHttpRequestException)] = MapBadRequest,
#pragma warning restore CS0618
            [typeof(ProfileAccessConflictException)] = _ => new(ApiResponseFactory.Error(
                "PROFILE_ACCESS_CONFLICT", "Profile access changed or is busy. Retry the request.",
                StatusCodes.Status409Conflict))
        });
    }

    private static ErrorHandlingResult MapBadRequest(Exception exception) =>
        ApiResponseFactory.TryForStatus(((BadHttpRequestException)exception).StatusCode, out var response)
            ? new(response) : Unexpected();

    private static FrozenDictionary<(string Code, int Status), ErrorHandlingResult> CreateAuthenticationErrors()
    {
        var errors = new Dictionary<(string Code, int Status), ErrorHandlingResult>();
        foreach (var code in new[] { "AUTH_FAILED", "ACCOUNT_PENDING_APPROVAL", "ACCOUNT_PENDING_VERIFICATION",
                     "ACCOUNT_REJECTED", "ACCOUNT_INACTIVE", "ACCOUNT_ACCESS_DENIED", "ACCOUNT_LOCKED", "MFA_REQUIRED" })
        {
            var failure = SignInErrors.ForCode(code);
            errors.Add((code, failure.StatusCode), new(ApiResponseFactory.Error(code, failure.Message, failure.StatusCode)));
        }
        ApiResponseFactory.TryForStatus(StatusCodes.Status401Unauthorized, out var invalidToken);
        ApiResponseFactory.TryForStatus(StatusCodes.Status403Forbidden, out var forbidden);
        errors.Add((ApiResponseFactory.InvalidTokenCode, 401), new(invalidToken));
        errors.Add((ApiResponseFactory.ForbiddenCode, 403), new(forbidden));
        Add("MISSING_REFRESH_TOKEN", "Refresh token is required.", 400);
        Add("REVOKE_SESSION_FAILED", "Could not revoke the session. Please try again.", 500);
        Add("INVALID_PLATE", "Plate does not match the supported Vietnamese application format.", 400);
        Add("VALIDATION_FAILED", "Validation failed.", 400);
        Add("VEHICLE_NOT_FOUND", "Vehicle was not found.", 404);
        Add("RESOURCE_NOT_FOUND", "Publication approval was not found.", 404);
        Add("PROFILE_NOT_FOUND", "Profile was not found.", 404);
        Add("VEHICLE_DEPENDENCY_UNAVAILABLE", "Vehicle identity changes are unavailable until active dependencies can be checked.", 503);
        Add("VEHICLE_RECONCILIATION_REQUIRED", "Vehicle binding requires reconciliation.", 409);
        Add("VEHICLE_BINDING_STALE", "Vehicle binding changed; revalidate before continuing.", 409);
        Add("PLATE_EXISTS", "A vehicle with this plate is already registered.", 409);
        Add("MEDIA_DISABLED", "Image uploads and reads are disabled.", 503);
        Add("MEDIA_UNAVAILABLE", "Image storage is temporarily unavailable.", 503);
        Add("MEDIA_NOT_FOUND", "Image was not found.", 404);
        Add("MEDIA_INVALID_IMAGE", "Provide a valid JPEG, PNG or WebP within the image limits.", 400);
        Add("MEDIA_EXPIRED", "Image has expired. Upload a new image.", 410);
        Add("MEDIA_PENDING", "Image upload is pending. Check its status or retry the same upload.", 409);
        Add("MEDIA_CONFLICT", "Image changed. Reload before retrying.", 409);
        Add("MEDIA_IDEMPOTENCY_CONFLICT", "Idempotency key was already used for different input.", 409);
        // Preserve existing workflow outcomes while exposing only reviewed fixed text.
        // CONTACT_UNVERIFIED has two existing contexts: OTP sign-in and Owner approval.
        Add("CONTACT_UNVERIFIED", "Use a verified contact for OTP sign in.", 401);
        Add("CONTACT_UNVERIFIED", "Verify required contact before approval.", 409);
        Add("CONTACT_EXISTS", "Email or phone is already registered.", 409);
        Add("EMAIL_EXISTS", "Email is already registered.", 409);
        Add("REGISTRATION_NOT_FOUND", "Registration was not found.", 404);
        Add("REGISTRATION_CLOSED", "Registration is no longer pending.", 409);
        Add("CHALLENGE_CLOSED", "Challenge is not available for this purpose.", 409);
        Add("OTP_LOCKED", "Too many incorrect codes. Try again after the lock expires.", 423);
        Add("OTP_COOLDOWN", "Wait before requesting another code.", 429);
        Add("OTP_EXPIRED", "Code has expired. Request a new code.", 400);
        Add("OTP_INVALID", "Incorrect verification code.", 400);
        Add("MFA_CHALLENGE_INVALID", "Sign-in verification expired or is invalid. Sign in again.", 401);
        Add("MFA_SETUP_EXPIRED", "Start authenticator setup again.", 400);
        Add("MFA_NOT_ENABLED", "Two-factor authentication is not enabled.", 409);
        Add("MFA_LOCKED", "Too many invalid codes. Try again after 15 minutes.", 423);
        Add("SETUP_TOKEN_INVALID", "Setup credential is invalid or expired. Verify your registered email to restore setup access.", 401);
        Add("SETUP_ALREADY_SAVED", "Setup has already been submitted.", 409);
        Add("APPROVAL_CONFLICT", "Approval context changed; reconcile the existing provisioning operation.", 409);
        Add("APPROVAL_IN_PROGRESS", "Approval has started. Retry approval to finish provisioning.", 409);
        Add("LOT_SETUP_REQUIRED", "Complete parking lot setup before approval.", 409);
        Add("OPERATOR_NOT_FOUND", "Pending Operator was not found in your authorized scope.", 404);
        Add("MFA_ALREADY_ENABLED", "MFA is already enabled.", 409);
        Add("MFA_INVALID", "Invalid authenticator code.", 400);
        Add("MFA_INVALID", "Invalid or already used verification code.", 401);
        Add("DELIVERY_NOT_FOUND", "Delivery was not found.", 404);
        Add("APPLICATION_NOT_FOUND", "Owner application was not found.", 404);
        Add("APPLICATION_CLOSED", "Owner application is no longer pending.", 409);
        Add("SITE_ACCESS_DENIED", "Every assigned site must be active and owned by this Owner.", 403);
        Add("USER_NOT_FOUND", "User was not found.", 404);
        Add("ACCOUNT_NOT_FOUND", "Account was not found.", 404);
        Add("ADMIN_ACCOUNT_PROTECTED", "Admin accounts cannot be changed through user management.", 409);
        Add("INVALID_STATUS_TRANSITION", "Verification or owner approval must complete before managing access.", 409);
        Add("IDEMPOTENCY_CONFLICT", "Idempotency key was already used for different input.", 409);
        Add("PARKING_UNAVAILABLE", "Parking service is unavailable. Please retry.", 503);
        Add("BOT_VERIFICATION_REQUIRED", "Bot verification token is required.", 400);
        Add("BOT_VERIFICATION_FAILED", "Bot verification failed.", 400);
        Add("BOT_VERIFICATION_EXPIRED", "Bot verification token has expired or was already used. Please try again.", 400);
        Add("BOT_VERIFICATION_UNAVAILABLE", "Bot verification service is temporarily unavailable. Please retry.", 503);
        return errors.ToFrozenDictionary();

        void Add(string code, string message, int status) =>
            errors.Add((code, status), new(ApiResponseFactory.Error(code, message, status), status >= 500));
    }
}
