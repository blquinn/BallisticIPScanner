using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using BallisticIPScanner.Models;

namespace BallisticIPScanner.Converters;

public sealed class HostStatusToBrushConverter : IValueConverter
{
    public static readonly HostStatusToBrushConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is HostStatus status
            ? status switch
            {
                HostStatus.Dead => Brushes.Red,
                HostStatus.AliveNoPorts => Brushes.CornflowerBlue,
                HostStatus.AliveWithPorts => Brushes.MediumSeaGreen,
                _ => Brushes.Gray
            }
            : Brushes.Gray;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
