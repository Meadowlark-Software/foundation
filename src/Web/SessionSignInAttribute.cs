using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Puts an MVC controller that signs people in under the session, as an <see cref="ISessionSignIn"/> puts minimal
/// endpoints there: <c>[SessionSignIn("api/session")]</c> on a controller with <c>[HttpPost("sign-in")]</c> answers
/// <c>api/session/sign-in</c>. Each action allows anonymous requests, since it is how a person without a session gets
/// one, and is limited by <see cref="RateLimits.SignIn"/>. The app maps it with <c>MapControllers</c>, as its other
/// controllers; it needs no <see cref="ISessionSignIn"/>.
/// </summary>
/// <remarks>
/// A controller's route comes from its attributes, not from the session's group, so the attribute names the session's
/// path, which <c>MapApi("api")</c> maps at <c>api/session</c>. A <c>[Route]</c> of the controller's own goes under it.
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

    /// <summary>Puts each of the controller's routes under <see cref="Session"/>, lets anyone in, and applies <see cref="RateLimits.SignIn"/>.</summary>
    public void Apply(ControllerModel controller)
    {
        var session = new AttributeRouteModel { Template = Session };
        if (controller.Selectors.Count == 0)
        {
            controller.Selectors.Add(new SelectorModel());
        }

        foreach (var selector in controller.Selectors)
        {
            selector.AttributeRouteModel = AttributeRouteModel.CombineAttributeRouteModel(session, selector.AttributeRouteModel);
            selector.EndpointMetadata.Add(new AllowAnonymousAttribute());
            selector.EndpointMetadata.Add(new EnableRateLimitingAttribute(RateLimits.SignIn));
        }
    }
}
