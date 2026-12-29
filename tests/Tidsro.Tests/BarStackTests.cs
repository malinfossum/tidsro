using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Tidsro.Models;
using Tidsro.Views;

namespace Tidsro.Tests;

public class BarStackTests
{
    private static TimetableBar Bar(string label) => new(
        new TimetableEntry(Guid.NewGuid(), label, "Monday", 9, 0, SoundChoice.None, true,
            0, 550, SegmentRole.Whole, 0, 1), IsToday: true);

    [Fact]
    public void It_draws_one_piece_per_bar_in_equal_shares() => RunSta(() =>
    {
        var bars = new[] { Bar("One"), Bar("Two") };
        var stack = new BarStack { Bars = bars };

        stack.Measure(new Size(3, 34));
        stack.Arrange(new Rect(0, 0, 3, 34));

        var pieces = stack.Children.Cast<Border>().ToList();
        Assert.Equal(bars, pieces.Select(p => (TimetableBar)p.DataContext));
        Assert.All(pieces, p => Assert.Equal(17, p.ActualHeight));
    });

    [Fact]
    public void A_new_week_replaces_the_old_pieces() => RunSta(() =>
    {
        var stack = new BarStack { Bars = new[] { Bar("One"), Bar("Two") } };

        stack.Bars = new[] { Bar("Three") };
        Assert.Single(stack.Children);

        stack.Bars = null;
        Assert.Empty(stack.Children);
    });

    // With a peer, every band a block passes through would read out as a nameless list.
    [Fact]
    public void A_screen_reader_never_meets_it() => RunSta(() =>
    {
        var stack = new BarStack { Bars = new[] { Bar("One") } };

        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(stack));
        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(stack.Children[0]));
    });

    private static void RunSta(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { test(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
