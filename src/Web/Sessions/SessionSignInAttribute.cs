using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Places an MVC controller that signs people in under the session's path, allowing anonymous requests limited by
/// <see cref="RateLimits.SignIn"/>.
/// </summary>
/// <remarks>
/// <para>
/// For example, <c>[SessionSignIn("api/session")]</c> on a controller with <c>[HttpPost("sign-in")]</c> maps
/// <c>api/session/sign-in</c>. A controller's own <c>[Route]</c> goes under the session's path. The app maps it with
/// <c>MapControllers</c>; it needs no <see cref="ISessionSignIn"/>.
/// </para>
/// <para>
/// An action with an authorization attribute, its own or its controller's, or an absolute route is left unchanged. The
/// actions are omitted from the OpenAPI document unless <see cref="Documented"/> is set. Conventions on the API's route
/// group, such as <c>ValidateRequests</c>, do not apply to controllers; use <c>[ApiController]</c>'s model validation.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SessionSignInAttribute : Attribute, IControllerModelConvention
{
    /// <summary>Initializes a new instance of the <see cref="SessionSignInAttribute"/> class.</summary>
    /// <param name="session">The session's path, such as <c>api/session</c>.</param>
    /// <exception cref="ArgumentException"><paramref name="session"/> is empty or <c>/</c>.</exception>
    public SessionSignInAttribute(string session)
    {
        var trimmed = session.Trim('/');
        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"A sign-in goes under the session's path, such as \"api/session\", not \"{session}\".", nameof(session));
        }

        Session = trimmed;
    }

    /// <summary>Gets the session's path, such as <c>api/session</c>, without a leading or trailing <c>/</c>.</summary>
    public string Session { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the actions appear in the OpenAPI document. The default is
    /// <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// Set it for a generated client that calls the sign-in, such as one that posts back a provider's code; leave it unset
    /// for a sign-in the client only navigates to.
    /// </remarks>
    public bool Documented { get; set; }

    /// <summary>
    /// Places the controller's routes under <see cref="Session"/>, omits them from the OpenAPI document unless
    /// <see cref="Documented"/> is set, and allows anonymous requests to each action, limited by
    /// <see cref="RateLimits.SignIn"/>.
    /// </summary>
    /// <param name="controller">The controller model.</param>
    /// <remarks>
    /// An action with an authorization attribute, its own or its controller's, such as <c>[Authorize]</c>, or an absolute
    /// route, such as <c>/elsewhere</c>, is neither opened to anonymous requests nor given the sign-in's limit.
    /// </remarks>
    public void Apply(ControllerModel controller)
    {
        // Left out by default, as the ISessionSignIn endpoints are: the client navigates to a sign-in, and calls none
        // through the document's types. On each action, as [ApiController] has already made each visible.
        if (!Documented)
        {
            controller.ApiExplorer.IsVisible = false;
            foreach (var action in controller.Actions)
            {
                action.ApiExplorer.IsVisible = false;
            }
        }

        var session = new AttributeRouteModel { Template = Session };
        if (controller.Selectors.Count == 0)
        {
            controller.Selectors.Add(new SelectorModel());
        }

        var leftAsItSays = controller.Attributes.OfType<IAuthorizeData>().Any();
        foreach (var selector in controller.Selectors)
        {
            leftAsItSays |= selector.AttributeRouteModel?.IsAbsoluteTemplate is true;
            selector.AttributeRouteModel = AttributeRouteModel.CombineAttributeRouteModel(session, selector.AttributeRouteModel);
        }

        foreach (var action in controller.Actions.Where(action => !leftAsItSays && !action.Attributes.OfType<IAuthorizeData>().Any()))
        {
            foreach (var selector in action.Selectors.Where(selector => selector.AttributeRouteModel?.IsAbsoluteTemplate is not true))
            {
                selector.EndpointMetadata.Add(new AllowAnonymousAttribute());
                selector.EndpointMetadata.Add(new EnableRateLimitingAttribute(RateLimits.SignIn));
            }
        }
    }
}
