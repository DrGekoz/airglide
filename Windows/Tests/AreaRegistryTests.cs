namespace Airglide;

/// The registry that lets each area of local actions keep to its own files: an area registers
/// its kind, its parser, its runner and its review row, and the shared grammar finds it.
public class AreaRegistryTests
{
    [Fact]
    public void AnAreaRegistersItsKindParserRunnerAndReviewRow()
    {
        int calls = 0;
        LocalActions.RegisterArea("probe", "Probing", text =>
        {
            calls++;
            return text == "probe the thing" ? new Step("probe", Text: "probe") : null;
        });
        ReviewLine.RegisterKind("probe", ActionEffect.OwnFiles);

        Assert.True(LocalActions.Handled("probe"));
        Assert.Equal("Probing", LocalActions.Progress("probe"));

        // The shared grammar falls through to the area once the built-in areas match nothing.
        var step = LocalActions.Parse("probe the thing");
        Assert.NotNull(step);
        Assert.Equal("probe", step!.Action);
        Assert.Equal("probe", step.Text);
        Assert.True(calls > 0);
        Assert.Null(LocalActions.Parse("tell me a joke"));

        // Its review row is in force: its own files only, so words said by the person run without asking.
        var facts = new ReviewFacts(Chooser.Person, "probe", "");
        Assert.Equal(ActionEffect.OwnFiles, ReviewLine.EffectOf(facts));
        Assert.Equal(ReviewNeed.Proceed, ReviewLine.Decide(facts).Need);
    }
}
