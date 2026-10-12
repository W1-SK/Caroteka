using System.Text.Json.Serialization;
using Caroteka.Api.Infrastructure.Errors;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Caroteka.Api.Infrastructure.Validation;

public static class ValidationSetup
{
    public static IMvcBuilder AddApiControllers(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<Program>();

        return services
            .AddControllers(options =>
            {
                // Required fields are FluentValidation's job (422), not model binding's (400).
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.Filters.Add<FluentValidationFilter>();
                UseGenericBindingMessages(options.ModelBindingMessageProvider);
            })
            .AddJsonOptions(options =>
            {
                options.AllowInputFormatterExceptionMessages = false;
                options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            })
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ProblemDetailsSetup.CreateBindingProblem);
    }

    // The defaults echo the submitted value back to the client.
    private static void UseGenericBindingMessages(DefaultModelBindingMessageProvider messages)
    {
        const string Invalid = "The value is not valid.";
        const string Required = "A value is required.";

        messages.SetAttemptedValueIsInvalidAccessor((_, _) => Invalid);
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => Invalid);
        messages.SetUnknownValueIsInvalidAccessor(_ => Invalid);
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => Invalid);
        messages.SetValueIsInvalidAccessor(_ => Invalid);
        messages.SetValueMustBeANumberAccessor(_ => "The value must be a number.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "The value must be a number.");
        messages.SetValueMustNotBeNullAccessor(_ => Required);
        messages.SetMissingBindRequiredValueAccessor(_ => Required);
        messages.SetMissingKeyOrValueAccessor(() => Required);
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "A non-empty request body is required.");
    }
}
