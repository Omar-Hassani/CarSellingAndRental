using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Helpers;

/// <summary>
/// Gives every validation attribute without its own message a standard English message, which the data-annotation
/// localizer then translates (e.g. [Required] -> "The {0} field is required." -> "حقل {0} مطلوب.").
/// </summary>
public class DefaultValidationMessages : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (attribute.ErrorMessage is not null || attribute.ErrorMessageResourceName is not null) continue;
            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => "The {0} field is required.",
                StringLengthAttribute { MinimumLength: > 0 } => "The {0} field must be between {2} and {1} characters.",
                StringLengthAttribute => "The {0} field must be at most {1} characters.",
                MinLengthAttribute => "The {0} field must be at least {1} characters.",
                RangeAttribute => "The {0} field must be between {1} and {2}.",
                EmailAddressAttribute => "The {0} field is not a valid email address.",
                PhoneAttribute => "The {0} field is not a valid phone number.",
                UrlAttribute => "The {0} field is not a valid URL.",
                CompareAttribute => "{0} and {1} do not match.",
                _ => null,
            };
        }
    }
}

/// <summary>
/// Translates the label of properties that have no [Display] attribute (e.g. Email, Password, Make), using the
/// property name as the key. Properties with [Display(Name = ...)] are already translated by MVC.
/// </summary>
public class LocalizedPropertyNames : IDisplayMetadataProvider
{
    private readonly IStringLocalizer localizer;

    public LocalizedPropertyNames(IStringLocalizer localizer)
    {
        this.localizer = localizer;
    }

    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property) return;
        if (context.Attributes.OfType<DisplayAttribute>().Any(a => a.Name is not null)) return;
        var name = context.Key.Name!;
        context.DisplayMetadata.DisplayName = () => localizer[name];
    }
}

public static class ValidationLocalization
{
    /// <summary>Translates the model-binding messages (e.g. a letter typed into a number field).</summary>
    public static void Localize(MvcOptions options, IStringLocalizer l)
    {
        var m = options.ModelBindingMessageProvider;
        m.SetValueMustBeANumberAccessor(field => l["The field {0} must be a number.", field]);
        m.SetAttemptedValueIsInvalidAccessor((value, field) => l["The value '{0}' is not valid for {1}.", value, field]);
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => l["The value '{0}' is not valid.", value]);
        m.SetValueIsInvalidAccessor(value => l["The value '{0}' is invalid.", value]);
        m.SetValueMustNotBeNullAccessor(value => l["The value '{0}' is invalid.", value]);
        m.SetMissingBindRequiredValueAccessor(field => l["A value for the '{0}' parameter or property was not provided.", field]);
        m.SetMissingKeyOrValueAccessor(() => l["A value is required."]);
        m.SetUnknownValueIsInvalidAccessor(field => l["The supplied value is invalid for {0}.", field]);
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => l["The supplied value is invalid."]);
        m.SetNonPropertyValueMustBeANumberAccessor(() => l["The field must be a number."]);
        m.SetMissingRequestBodyRequiredValueAccessor(() => l["A non-empty request body is required."]);
    }
}

/// <summary>Identity's account errors (registration, passwords) in the current language.</summary>
public class LocalizedIdentityErrorDescriber : IdentityErrorDescriber
{
    private readonly IStringLocalizer<SharedResource> l;

    public LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> l)
    {
        this.l = l;
    }

    private IdentityError Error(string code, LocalizedString text) => new() { Code = code, Description = text };

    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), l["The email '{0}' is already registered.", email]);
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), l["The email '{0}' is already registered.", userName]);
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), l["The email '{0}' is not valid.", email ?? ""]);
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), l["The email '{0}' is not valid.", userName ?? ""]);
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), l["Passwords must be at least {0} characters.", length]);
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), l["Passwords must have at least one digit (0-9)."]);
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), l["Passwords must have at least one lowercase letter (a-z)."]);
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), l["Passwords must have at least one uppercase letter (A-Z)."]);
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), l["Passwords must have at least one symbol."]);
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), l["Incorrect password."]);
    public override IdentityError DefaultError() => Error(nameof(DefaultError), l["Something went wrong. Please try again."]);
}
