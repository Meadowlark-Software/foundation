using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that validate requests before the endpoint runs.</summary>
public static class RequestValidationEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Validates each argument of the endpoints against its data annotations, at any depth, and its
    /// <c>IValidatableObject.Validate</c>, and answers an invalid request 400 as <c>Problems.Invalid</c> does, without
    /// running the endpoint.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the endpoint convention builder.</typeparam>
    /// <param name="builder">The endpoints to validate.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Each field is named by its JSON path, such as <c>items[0].name</c> or, in a dictionary,
    /// <c>prices[Tea].amount</c>, with a code for each rule it breaks: the rule's <c>ErrorMessage</c> when set to a
    /// code with no spaces, such as <c>needsTenLetters</c>; otherwise <c>required</c>, <c>tooLong</c>,
    /// <c>tooShort</c>, <c>outOfRange</c>, <c>notEmail</c>, <c>notUrl</c>, <c>notPhone</c>, <c>notMatching</c>,
    /// <c>notAllowed</c>, or <c>notSame</c>; otherwise the rule's name. A missing required value is only
    /// <c>required</c>. <c>IValidatableObject</c>'s messages are codes too.
    /// </para>
    /// <para>
    /// <c>MapApi</c> does this for every endpoint on the API's group. An endpoint whose arguments have no rules costs nothing.
    /// </para>
    /// </remarks>
    public static TBuilder ValidateRequests<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint => endpoint.FilterFactories.Add(RequestValidation.Create));
        return builder;
    }
}
