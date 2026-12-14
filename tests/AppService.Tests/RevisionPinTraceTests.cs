using TomeStack.RulesCore;

namespace TomeStack.AppService.Tests;

/// <summary>
/// Content revisions are immutable (SPEC I-06): publishing a newer revision B of content that a character pins at revision A
/// leaves the character on A. Its computed field and the trace that explains it stay exactly as before, until the player
/// confirms the update. Original fixtures only.
/// </summary>
public class RevisionPinTraceTests
{
    [Fact]
    public void A_character_pinned_to_revision_A_keeps_its_value_and_trace_after_B_is_published_until_the_update_is_applied()
    {
        using var temp = new TempApp();
        var source = temp.App.CreateHomebrewSource(new("Test Pin Trace Homebrew", [RulesFamilies.Srd51, RulesFamilies.Srd521]));
        var contentId = Guid.NewGuid();
        ContentReference Publish(string summary, string bonus) =>
            temp.App.Publish(temp.App.SaveDraft(new ContentRevision
            {
                ContentId = contentId, RevisionId = Guid.Empty, Kind = ContentKind.Feat, Name = "Test Fixture Pin Knack",
                RulesFamilies = [RulesFamilies.Srd51, RulesFamilies.Srd521], Provenance = new(source.Id, new PageRef(1)),
                Status = RevisionStatus.Draft, Summary = summary,
                Effects = [new ModifierEffect { Id = "knack", Operation = ModifierOperation.Bonus, Target = FieldIds.Initiative, Value = bonus }],
            })).Published;

        var revisionA = Publish("Knack A", "1");
        var fixture = TempApp.LoadFixture<Character>("characters/m1-acceptance-srd521-brenna.json");
        var saved = temp.App.SaveCharacter(fixture with { Pins = [.. fixture.Pins, revisionA] });
        var id = saved.Character.Id;

        var before = temp.App.GetCharacter(id).Sheet.Field(FieldIds.Initiative);
        Assert.Contains(before.Trace, t => t.Origin.Content == revisionA);
        var valueBefore = before.Value;
        var traceBefore = TempApp.Json(before.Trace);

        // Revision B is published: the character is offered it, but nothing about it changes.
        var revisionB = Publish("Knack B, stronger", "2");
        Assert.NotEqual(revisionA.RevisionId, revisionB.RevisionId);
        var offer = Assert.Single(temp.App.AvailableUpdates(id), o => o.From.ContentId == contentId);
        Assert.Equal((revisionA, revisionB), (offer.From, offer.To));

        var pinned = temp.App.GetCharacter(id);
        Assert.Contains(revisionA, pinned.Character.Pins);
        Assert.DoesNotContain(revisionB, pinned.Character.Pins);
        var after = pinned.Sheet.Field(FieldIds.Initiative);
        Assert.Equal(valueBefore, after.Value);
        Assert.Equal(traceBefore, TempApp.Json(after.Trace));
        Assert.DoesNotContain(after.Trace, t => t.Origin.Content == revisionB);

        // Only the confirmed update moves the character to B, and then the trace points at B.
        var updated = temp.App.ApplyUpdate(id, revisionA, revisionB, confirm: true);
        var adopted = updated.Sheet.Field(FieldIds.Initiative);
        Assert.Equal(valueBefore + 1, adopted.Value);
        Assert.Contains(adopted.Trace, t => t.Origin.Content == revisionB);
        Assert.DoesNotContain(adopted.Trace, t => t.Origin.Content == revisionA);
    }
}
