using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class ProgressStepsViewModelTests
{
    private readonly ProgressStepsViewModel _progress = new();

    public ProgressStepsViewModelTests()
    {
        _progress.Reset(["Reading", "Checking", "Matching"]);
    }

    [Fact]
    public void Show_MarksEarlierStepsDoneAndLaterOnesPending()
    {
        _progress.Show(1, 3, 12, "3 of 12");

        Assert.True(_progress.Steps[0].IsDone);
        Assert.True(_progress.Steps[1].IsActive);
        Assert.Equal("3 of 12", _progress.Steps[1].Detail);
        Assert.True(_progress.Steps[2].IsPending);
        Assert.Equal(25, _progress.Percentage);
    }

    [Fact]
    public void Show_IgnoresAnOlderCountForTheSameStep()
    {
        _progress.Show(0, 50, 100, "50 of 100");
        _progress.Show(0, 40, 100, "40 of 100");

        Assert.Equal("50 of 100", _progress.Steps[0].Detail);
        Assert.Equal(50, _progress.Percentage);
    }

    [Fact]
    public void Show_StartsAStepAgainFromZero()
    {
        _progress.Show(0, 50, 100, "50 of 100");
        _progress.Show(0, 0, 100, "0 of 100");

        Assert.Equal("0 of 100", _progress.Steps[0].Detail);
        Assert.Equal(0, _progress.Percentage);
    }

    [Fact]
    public void Complete_MarksEveryStepDone()
    {
        _progress.Show(0, 1, 10, "1 of 10");
        _progress.Complete();

        Assert.All(_progress.Steps, step => Assert.True(step.IsDone));
        Assert.Equal(100, _progress.Percentage);
    }

    [Fact]
    public void Show_WithoutACount_MakesTheBarIndeterminate()
    {
        _progress.Show(0, 0, 0, string.Empty);

        Assert.True(_progress.IsIndeterminate);

        _progress.Show(1, 1, 4, "1 of 4");

        Assert.False(_progress.IsIndeterminate);
    }

    [Fact]
    public void Reset_ClearsTheHeading()
    {
        _progress.Heading = "Installing WCML";

        _progress.Reset(["Reading"]);

        Assert.Empty(_progress.Heading);
    }
}
