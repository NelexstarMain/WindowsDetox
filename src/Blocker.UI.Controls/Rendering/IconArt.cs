using Avalonia.Media;

namespace Blocker.UI.Controls.Rendering;

/// <summary>
/// Rounded icon art on a 24 by 24 grid, drawn with a 2 unit round stroke. The outline geometry strokes every shape; the filled
/// geometry fills the body, keeps the strokes and knocks the details and the accent out. Both are fill-only geometries.
/// </summary>
public sealed class IconArt
{
    private const double Stroke = 2;
    private const double BoldStroke = 3;

    private readonly string _body;
    private readonly string _strokes;
    private readonly string _detail;
    private readonly string _accent;
    private readonly Lazy<Geometry> _outline;
    private readonly Lazy<Geometry> _filled;

    /// <summary>Initializes the art from SVG path data strings; an empty string means the part is absent.</summary>
    /// <param name="body">Closed silhouette shapes, filled in the filled variant.</param>
    /// <param name="strokes">Open or closed strokes that stay solid in both variants.</param>
    /// <param name="detail">Strokes that are drawn in the outline variant and cut out of the filled variant.</param>
    /// <param name="accent">One small filled dot or blob; it becomes a hole where it lies inside the filled body.</param>
    public IconArt(string body, string strokes = "", string detail = "", string accent = "")
    {
        _body = body;
        _strokes = strokes;
        _detail = detail;
        _accent = accent;
        _outline = new Lazy<Geometry>(BuildOutline);
        _filled = new Lazy<Geometry>(BuildFilled);
    }

    /// <summary>Gets the stroked variant as a fill-only geometry.</summary>
    public Geometry Outline => _outline.Value;

    /// <summary>Gets the filled variant used for selected or active state.</summary>
    public Geometry Filled => _filled.Value;

    private static Geometry? Parse(string data) => data.Length == 0 ? null : Geometry.Parse(data);

    private static Geometry? Widen(Geometry? geometry, double thickness) =>
        geometry?.GetWidenedGeometry(new Pen(Brushes.Black, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round));

    private static Geometry? Combine(Geometry? first, Geometry? second, GeometryCombineMode mode) =>
        first is null ? (mode == GeometryCombineMode.Exclude ? null : second) :
        second is null ? first :
        new CombinedGeometry(mode, first, second);

    private static Geometry? Group(params Geometry?[] parts)
    {
        var group = new GeometryGroup { FillRule = FillRule.NonZero };
        foreach (Geometry? part in parts)
        {
            if (part is not null)
            {
                group.Children.Add(part);
            }
        }

        return group.Children.Count == 0 ? null : group;
    }

    private Geometry BuildOutline()
    {
        Geometry? lines = Widen(Group(Parse(_body), Parse(_strokes), Parse(_detail)), Stroke);
        return Combine(lines, Parse(_accent), GeometryCombineMode.Union) ?? new GeometryGroup();
    }

    private Geometry BuildFilled()
    {
        Geometry? body = Parse(_body);
        Geometry? strokes = Parse(_strokes);
        Geometry? solid = body is null
            ? Widen(strokes, BoldStroke)
            : Combine(body, Widen(Group(body, strokes), Stroke), GeometryCombineMode.Union);
        Geometry? cut = Combine(solid, Widen(Parse(_detail), Stroke), GeometryCombineMode.Exclude);
        return Combine(cut, Parse(_accent), GeometryCombineMode.Xor) ?? new GeometryGroup();
    }
}
