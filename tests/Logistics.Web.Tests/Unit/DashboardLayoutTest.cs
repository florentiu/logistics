using Logistics.Web.Modules.Planning.Dashboard;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Aranjarea panoului principal: cea implicită și regulile unei aranjări salvate (widgeturi
/// cunoscute, o singură dată, în grilă, nu mai mici decât minimul, fără suprapuneri).
/// </summary>
public sealed class DashboardLayoutTest
{
    private readonly DashboardLayoutValidator validator = new();

    [Fact]
    public void TheDefaultLayoutHasEveryWidgetAndIsValid()
    {
        Assert.True(validator.Validate(DashboardLayout.Default).IsValid);
        Assert.Equal(DashboardLayout.Kinds.Select(kind => kind.Id).Order(), DashboardLayout.Default.Widgets.Select(widget => widget.Id).Order());
        Assert.Empty(DashboardLayout.Default.Hidden());
    }

    [Fact]
    public void WidgetsAreReadTopToBottomLeftToRightAndTheMissingOnesAreHidden()
    {
        var layout = new DashboardLayout([new("zones", 0, 4, 12, 6), new("methods", 6, 0, 6, 4), new("attention", 0, 0, 6, 4)]);

        Assert.True(validator.Validate(layout).IsValid);
        Assert.Equal(["attention", "methods", "zones"], layout.InReadingOrder().Select(widget => widget.Id));
        Assert.Equal(["fleet"], layout.Hidden().Select(kind => kind.Id));
    }

    [Fact]
    public void AnEmptyPanelIsAllowed() => Assert.True(validator.Validate(new DashboardLayout([])).IsValid);

    [Theory]
    [InlineData("necunoscut", 0, 0, 6, 6, "Widget necunoscut.")]
    [InlineData("attention", 8, 0, 6, 6, "Widgetul e prea îngust sau iese din grilă.")]
    [InlineData("attention", -1, 0, 6, 6, "Widgetul iese din grilă.")]
    [InlineData("methods", 0, 0, 3, 6, "Widgetul e prea îngust sau iese din grilă.")] // cel puțin 4 coloane
    [InlineData("attention", 0, 0, 6, 2, "Widgetul e prea scund sau mai înalt de 30 de rânduri.")]
    [InlineData("attention", 0, 0, 6, 31, "Widgetul e prea scund sau mai înalt de 30 de rânduri.")]
    [InlineData("attention", 0, 201, 6, 6, "Widgetul iese din grilă.")]
    public void AWidgetOutsideTheGridOrTooSmallIsRefused(string id, int x, int y, int w, int h, string message)
    {
        var result = validator.Validate(new DashboardLayout([new(id, x, y, w, h)]));

        Assert.Equal([message], result.Errors.Select(error => error.ErrorMessage));
    }

    [Fact]
    public void AWidgetTwiceOrTwoOnTheSameCellsAreRefused()
    {
        var twice = validator.Validate(new DashboardLayout([new("fleet", 0, 0, 6, 6), new("fleet", 6, 0, 6, 6)]));
        Assert.Equal(["Un widget apare de două ori."], twice.Errors.Select(error => error.ErrorMessage));

        var overlapping = validator.Validate(new DashboardLayout([new("fleet", 0, 0, 6, 6), new("zones", 5, 5, 6, 6)]));
        Assert.Equal(["Widgeturile se suprapun."], overlapping.Errors.Select(error => error.ErrorMessage));

        // lipite: nu se suprapun
        Assert.True(validator.Validate(new DashboardLayout([new("fleet", 0, 0, 6, 6), new("zones", 6, 0, 6, 6), new("methods", 0, 6, 12, 4)])).IsValid);
    }

    [Fact]
    public void WidgetsTheAppNoLongerHasAreDroppedFromASavedLayout()
    {
        var saved = new DashboardLayout([new("attention", 0, 0, 6, 6), new("vechi", 6, 0, 6, 6)]);

        Assert.Equal(["attention"], saved.WithoutUnknown().Widgets.Select(widget => widget.Id));
    }
}
