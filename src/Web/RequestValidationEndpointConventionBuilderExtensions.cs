using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>Refuses a request that breaks its type's rules before the endpoint runs.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class RequestValidationEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Checks each argument of the endpoints, such as the record a request's body is read into, against the data
    /// annotations on its properties, at any depth, and its own <c>IValidatableObject.Validate</c>, and answers a request
    /// that breaks any as <c>Problems.Invalid</c> does, 400, without running the endpoint: each field named by its path in
    /// the JSON, such as <c>items[0].name</c>, with a code for each rule it breaks: the rule's <c>ErrorMessage</c>, when
    /// the type sets it to a code, a word with no space such as <c>needsTenLetters</c>, else <c>required</c>, <c>tooLong</c>, <c>tooShort</c>, <c>outOfRange</c>, <c>notEmail</c>,
    /// <c>notUrl</c>, <c>notPhone</c>, <c>notMatching</c>, <c>notAllowed</c> or <c>notSame</c>, else the rule's name. A
    /// missing required value is only <c>required</c>; <c>IValidatableObject</c>'s messages are codes too. <c>MapApi</c> does this for every endpoint on the API's group. An endpoint whose arguments have no rules costs
    /// nothing.
    /// </summary>
    public static TBuilder ValidateRequests<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint => endpoint.FilterFactories.Add(RequestValidation.Create));
        return builder;
    }
}
