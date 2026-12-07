using System.Security.Claims;
using Meadowlark.Foundation.Web;
using Meadowlark.Starling.Notes.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Starling.Notes.WebApi;

// Static because extension methods must be.
public static class NoteEndpoints
{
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

    // Every endpoint needs a signed-in person. They are known by their NameIdentifier claim, else their Name, as their
    // sessions and rate limits are, so two people of the same name never share notes, and a renamed one keeps theirs.
    private static string AuthorOf(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.Identity?.Name
        ?? throw new InvalidOperationException("The signed-in person has neither a NameIdentifier nor a Name claim.");
}
