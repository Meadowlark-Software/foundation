using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Puts an MVC controller that signs people in under the session, as an <see cref="ISessionSignIn"/> puts minimal
/// endpoints there: <c>[SessionSignIn("api/session")]</c> on a controller with <c>[HttpPost("sign-in")]</c> answers
/// <c>api/session/sign-in</c>. Each action allows anonymous requests, since it is how a person without a session gets
/// one, and is limited by <see cref="RateLimits.SignIn"/>, unless it carries an authorization attribute, its own or its
/// controller's, or an absolute route. The actions are left out of the OpenAPI document unless <see cref="Documented"/> is
/// set. The app maps it with
/// <c>MapControllers</c>, as its other controllers; it needs no <see cref="ISessionSignIn"/>.
/// </summary>
/// <remarks>
/// A controller's route comes from its attributes, not from the session's group, so the attribute names the session's
/// path, which <c>MapApi()</c> maps at <c>api/session</c>. A <c>[Route]</c> of the controller's own goes under it.
/// Conventions added to the API's group, such as <c>ValidateRequests</c>, are a minimal API's and do not reach a
/// controller; MVC's own, such as <c>[ApiController]</c>'s model validation, take their place.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SessionSignInAttribute : Attribute, IControllerModelConvention
{
    /// <summary>Puts the controller under <paramref name="session"/>, the session's path, such as <c>api/session</c>.</summary>
    /// <exception cref="ArgumentException"><paramref name="session"/> is empty, so the sign-in would not be under the session.</exception>
    public SessionSignInAttribute(string session)
    {
        var trimmed = session.Trim('/');
        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"A sign-in goes under the session's path, such as \"api/session\", not \"{session}\".", nameof(session));
        }

        Session = trimmed;
    }

    /// <summary>The session's path, such as <c>api/session</c>, without a leading or trailing <c>/</c>.</summary>
    public string Session { get; }

    /// <summary>
    /// Whether the actions stay in the API explorer, and so in the OpenAPI document, as the app's other controllers' do:
    /// <c>[SessionSignIn("api/session", Documented = true)]</c>, for a client whose types are generated from the document
    /// and that calls the sign-in through them, such as one that posts back a provider's code. False unless set, which
    /// leaves them out, for a sign-in the client only navigates to.
    /// </summary>
    public bool Documented { get; set; }

    /// <summary>
    /// Puts each of the controller's routes under <see cref="Session"/>, leaves it out of the OpenAPI document unless
    /// <see cref="Documented"/> is set, and lets
    /// anyone reach each action that does not ask otherwise, within <see cref="RateLimits.SignIn"/>.
    /// </summary>
    /// <remarks>
    /// An action that carries an authorization attribute, its own or its controller's, such as <c>[Authorize]</c>, or
    /// whose route is absolute, such as <c>/elsewhere</c>, so it is not under the session, is left as it says: it is not
    /// opened to anyone, nor given the sign-in's limit.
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
