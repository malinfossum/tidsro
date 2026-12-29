using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Tidsro.Models;

namespace Tidsro.Views;

/// <summary>Draws one lane's bars in equal shares, top to bottom. A panel and not an ItemsControl:
/// WPF hands every ItemsControl an automation peer, even one that asks for none, and a screen reader
/// would then meet a nameless list in every band a block passes through.</summary>
public sealed class BarStack : UniformGrid
{
    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(
        nameof(Bars), typeof(IReadOnlyList<TimetableBar>), typeof(BarStack),
        new PropertyMetadata(null, (d, _) => ((BarStack)d).Rebuild()));

    public static readonly DependencyProperty BarStyleProperty = DependencyProperty.Register(
        nameof(BarStyle), typeof(Style), typeof(BarStack),
        new PropertyMetadata(null, (d, _) => ((BarStack)d).Rebuild()));

    public BarStack() => Columns = 1;

    public IReadOnlyList<TimetableBar>? Bars
    {
        get => (IReadOnlyList<TimetableBar>?)GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    /// <summary>What every piece looks like. Each one gets its <see cref="TimetableBar"/> as data
    /// context, so the style's triggers answer for that piece alone.</summary>
    public Style? BarStyle
    {
        get => (Style?)GetValue(BarStyleProperty);
        set => SetValue(BarStyleProperty, value);
    }

    private void Rebuild()
    {
        Children.Clear();
        foreach (var bar in Bars ?? Array.Empty<TimetableBar>())
            Children.Add(new Border { Style = BarStyle, DataContext = bar });
    }
}
