using System.Security.Claims;
using Meadowlark.Foundation.Web;
using Meadowlark.Starling.Notes.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Starling.Notes.WebApi;

/// <summary>The signed-in person's notes, under <c>notes</c>.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class NoteEndpoints
{
    /// <summary>Maps the notes endpoints under <paramref name="api"/>, the group every slice is mapped under.</summary>
    public static RouteGroupBuilder MapNotes(this IEndpointRouteBuilder api)
    {
        var notes = api.MapGroup("notes").WithTags("Notes");
        notes.MapGet(string.Empty, ListNotes).WithName(nameof(ListNotes));
        notes.MapPost(string.Empty, WriteNote).WithName(nameof(WriteNote));
        return notes;
    }

    private static async Task<Ok<IReadOnlyList<Note>>> ListNotes(ClaimsPrincipal user, INoteService notes, CancellationToken cancellationToken) =>
        TypedResults.Ok(await notes.ListAsync(AuthorOf(user), cancellationToken));

    private static async Task<Results<Created<Note>, ValidationProblem>> WriteNote(
        ClaimsPrincipal user, NewNote note, INoteService notes, CancellationToken cancellationToken) =>
        await notes.WriteAsync(AuthorOf(user), note, cancellationToken) switch
        {
            WriteNoteOutcome.Written written => TypedResults.Created($"notes/{written.Note.Id}", written.Note),
            WriteNoteOutcome.Refused refused => Problems.Invalid(("text", refused.Code)),
        };

    // Every endpoint needs a signed-in person, and sign-in names them, as the session endpoint reads it.
    private static string AuthorOf(ClaimsPrincipal user) =>
        user.Identity?.Name ?? throw new InvalidOperationException("The signed-in person has no name claim.");
}
