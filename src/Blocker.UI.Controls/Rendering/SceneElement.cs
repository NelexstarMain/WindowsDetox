using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Host rendering of a <see cref="UiScene"/>: the drawn world plus, when allowed, two buttons that turn the camera by a quarter and a right-drag that turns it freely.</summary>
internal sealed class SceneElement : Grid
{
    private static readonly Geometry TurnLeftIcon = Geometry.Parse("M5.1 4a.9.9 0 0 1 .9.9V8.3A8 8 0 1 1 4 12a.9.9 0 0 1 1.8 0 6.2 6.2 0 1 0 2.2-4.7H10a.9.9 0 0 1 0 1.8H5.1a.9.9 0 0 1-.9-.9V4.9a.9.9 0 0 1 .9-.9Z");
    private static readonly Geometry TurnRightIcon = Geometry.Parse("M18.9 4a.9.9 0 0 0-.9.9V8.3A8 8 0 1 0 20 12a.9.9 0 0 0-1.8 0 6.2 6.2 0 1 1-2.2-4.7H14a.9.9 0 0 0 0 1.8h4.9a.9.9 0 0 0 .9-.9V4.9a.9.9 0 0 0-.9-.9Z");

    private static readonly ConditionalWeakTable<Dictionary<string, double>, Dictionary<string, Dictionary<string, SceneMotion.Glide>>> GlideMemory = new();
    private static readonly ConditionalWeakTable<Dictionary<string, double>, Dictionary<string, InputState>> KeyboardMemory = new();

    /// <summary>Gets a value indicating whether the scene takes the height it is offered instead of its own height.</summary>
    public bool FillsAvailableHeight { get; private set; }

    /// <summary>Makes the scene take all the height it is offered, so it follows the size of its card.</summary>
    public void FillAvailableHeight()
    {
        FillsAvailableHeight = true;
        Height = double.NaN;
    }

    /// <summary>Initializes a new instance of the <see cref="SceneElement"/> class.</summary>
    /// <param name="scene">The node to render.</param>
    /// <param name="raise">Receives the actions for the plugin.</param>
    /// <param name="yaws">Camera yaw in degrees per scene id, kept across re-renders.</param>
    public SceneElement(UiScene scene, Action<UiAction> raise, Dictionary<string, double> yaws)
    {
        Height = scene.Height;
        Dictionary<string, InputState> keyboards = KeyboardMemory.GetOrCreateValue(yaws);
        if (!keyboards.TryGetValue(scene.Id, out InputState? keyboard))
        {
            keyboard = new InputState();
            keyboards[scene.Id] = keyboard;
        }

        var surface = new SceneSurface(scene, raise, yaws.GetValueOrDefault(scene.Id), GlideMemory.GetOrCreateValue(yaws), keyboard)
        {
            YawChanged = yaw => yaws[scene.Id] = yaw,
        };
        AutomationProperties.SetName(surface, scene.Label ?? string.Empty);
        AutomationProperties.SetAutomationId(surface, scene.Id);
        Children.Add(surface);
        if (!scene.AllowRotate)
        {
            return;
        }

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        buttons.Children.Add(TurnButton(TurnLeftIcon, "Turn view left", counterClockwise: true));
        buttons.Children.Add(TurnButton(TurnRightIcon, "Turn view right", counterClockwise: false));
        Children.Add(buttons);

        Button TurnButton(Geometry icon, string name, bool counterClockwise)
        {
            var button = new Button
            {
                Width = 32,
                Height = 32,
                MinHeight = 0,
                Padding = new Thickness(0),
                Margin = new Thickness(2, 0, 0, 0),
                Content = new PathIcon { Data = icon, Width = 16, Height = 16 },
            };
            ToolTip.SetTip(button, name);
            Styled(button, "Blocker.Button.Subtle");
            AutomationProperties.SetName(button, name);
            button.Click += (_, _) => surface.TurnTo(SceneCamera.NextQuarter(surface.TargetYaw, counterClockwise));
            return button;
        }
    }

    /// <summary>The keyboard tile cursor, keyboard focus and hover mark of one scene, kept across re-renders.</summary>
    private sealed class InputState
    {
        public (int Column, int Row)? Cursor { get; set; }

        public bool Focused { get; set; }

        public string? HoverItem { get; set; }

        public (int Column, int Row)? HoverTile { get; set; }
    }

    /// <summary>Draws the projected polygons and turns mouse input into item clicks, tile picks and, with the right button, camera yaw.</summary>
    private sealed class SceneSurface : Control
    {
        private const double Inset = 8;

        private readonly UiScene _scene;
        private readonly Action<UiAction> _raise;
        private readonly Dictionary<Color, IBrush> _brushes = [];
        private static readonly IBrush ShadowBrush = CreateShadowBrush();
        private static readonly IBrush CastShadowBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x0A, 0x22, 0x14));
        private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
        private static readonly Cursor TurnCursor = new(StandardCursorType.SizeWestEast);
        private static readonly WriteableBitmap FoliageTexture = CreateTexture(7, PaintFoliage);
        private static readonly WriteableBitmap GrassTexture = CreateTexture(11, PaintGrass);
        private static readonly WriteableBitmap SoilTexture = CreateTexture(13, PaintSoil);

        private readonly Dictionary<SceneMaterial, ImageBrush> _scaledTextures = [];

        private readonly Dictionary<Color, Pen> _seams = [];
        private readonly Dictionary<Color, IBrush> _gradients = [];
        private readonly Dictionary<string, UiSceneItem> _itemsById;
        private readonly HashSet<(int, int)> _occupied;
        private SceneProjection _projection;
        private double _yaw;
        private double _dragStartX;
        private double _dragStartYaw;
        private bool _dragging;
        private Point? _leftPress;
        private double _scale = 1;
        private Vector _offset;
        private (int Column, int Row)? _hoverTile;
        private string? _hoverItem;
        private readonly Dictionary<string, SceneMotion.Glide> _glides;
        private readonly Dictionary<string, double> _hoverAmounts = [];
        private readonly List<(TimeSpan Time, double X)> _dragSamples = [];
        private (int Column, int Row)? _shownTile;
        private double _tileAmount;
        private double _turnFrom;
        private double _turnTo;
        private TimeSpan _turnStart;
        private TimeSpan _turnDuration;
        private bool _turnEasesOut;
        private bool _turning;
        private double _inertiaVelocity;
        private TimeSpan _lastFrame;
        private bool _subscribed;
        private int _loopId;
        private readonly InputState _keyboard;

        public SceneSurface(UiScene scene, Action<UiAction> raise, double yaw, Dictionary<string, Dictionary<string, SceneMotion.Glide>> memory, InputState keyboard)
        {
            _scene = scene;
            _keyboard = keyboard;
            _raise = raise;
            _yaw = SceneCamera.Normalize(yaw);
            _itemsById = scene.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
            _occupied = [.. scene.Items.Select(i => (i.Column, i.Row))];
            Dictionary<string, UiSceneModel> models = scene.Models.ToDictionary(m => m.Key, StringComparer.Ordinal);
            Dictionary<string, (double X, double Z)> centres = [];
            foreach (UiSceneItem item in scene.Items)
            {
                if (models.TryGetValue(item.Model, out UiSceneModel? model))
                {
                    centres[item.Id] = SceneMotion.Centroid(item, model);
                }
            }

            _glides = SceneMotion.Reconcile(memory.GetValueOrDefault(scene.Id) ?? [], centres, Now, Motion.Enabled);
            memory[scene.Id] = _glides;
            _projection = ProjectNow();
            Focusable = scene.Items.Count > 0 || scene.AllowPick || scene.AllowRotate;
            AttachedToVisualTree += (_, _) =>
            {
                EnsureRunning();
                RestoreKeyboardFocus();
            };
            DetachedFromVisualTree += (_, _) => StopAnimating();
        }

        private static TimeSpan Now => TimeSpan.FromSeconds(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

        private SceneProjection ProjectNow()
        {
            TimeSpan now = Now;
            Dictionary<string, (double X, double Z)> offsets = [];
            foreach ((string id, SceneMotion.Glide glide) in _glides)
            {
                if (glide.IsActive(now))
                {
                    offsets[id] = glide.Remaining(now);
                }
            }

            return SceneMath.Project(_scene, _yaw, offsets);
        }

        private static IBrush CreateShadowBrush() =>
            new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0x70, 0x10, 0x18, 0x08), 0),
                    new GradientStop(Color.FromArgb(0x38, 0x10, 0x18, 0x08), 0.55),
                    new GradientStop(Color.FromArgb(0x00, 0x10, 0x18, 0x08), 1),
                },
            }.ToImmutable();

        public Action<double>? YawChanged { get; init; }

        public double Yaw => _yaw;

        /// <summary>Gets the yaw the view is turning to, or the current yaw when it is still.</summary>
        public double TargetYaw => _turning ? _turnTo : _yaw;

        /// <summary>
        /// Turns the view to <paramref name="yaw"/> the shorter way around over a time proportional to the angle; a turn started while
        /// another is running continues from the current yaw with an ease-out.
        /// </summary>
        public void TurnTo(double yaw)
        {
            _inertiaVelocity = 0;
            if (!Motion.Enabled || !IsEffectivelyVisible)
            {
                _turning = false;
                SetYaw(yaw);
                return;
            }

            _turnFrom = _yaw;
            _turnTo = SceneCamera.Normalize(yaw);
            _turnEasesOut = _turning;
            _turnDuration = SceneMotion.TurnDuration(Math.Abs(SceneCamera.Normalize(_turnTo - _turnFrom + 180) - 180));
            _turnStart = Now;
            _turning = true;
            EnsureRunning();
        }

        private void EnsureRunning()
        {
            if (_subscribed || !IsEffectivelyVisible || !Motion.Enabled || !HasWork(Now) || TopLevel.GetTopLevel(this) is not { } top)
            {
                return;
            }

            _subscribed = true;
            _lastFrame = Now;
            RequestFrame(top);
        }

        private void RequestFrame(TopLevel top)
        {
            int loop = ++_loopId;
            top.RequestAnimationFrame(_ => OnFrame(loop));
        }

        private bool HasWork(TimeSpan now) =>
            _turning || !SceneMotion.IsResting(_inertiaVelocity) || _glides.Values.Any(g => g.IsActive(now)) || HoverIsMoving();

        private bool HoverIsMoving() =>
            _hoverAmounts.Any(a => a.Value != (a.Key == _hoverItem ? 1 : 0))
            || (_hoverItem is not null && !_hoverAmounts.ContainsKey(_hoverItem))
            || _tileAmount != (_hoverTile is null ? 0 : 1);

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property != IsVisibleProperty)
            {
                return;
            }

            if (IsEffectivelyVisible)
            {
                EnsureRunning();
            }
            else
            {
                FinishAnimations();
            }
        }

        private void OnFrame(int loop)
        {
            if (loop != _loopId || !_subscribed)
            {
                return;
            }

            if (!IsEffectivelyVisible)
            {
                FinishAnimations();
                return;
            }

            TimeSpan now = Now;
            TimeSpan elapsed = now - _lastFrame;
            _lastFrame = now;
            StepTurn(now);
            StepInertia(elapsed);
            StepHover(elapsed);
            if (_glides.Values.Any(g => g.IsActive(now)))
            {
                _projection = ProjectNow();
            }

            InvalidateVisual();
            if (!HasWork(now))
            {
                StopAnimating();
            }
            else if (TopLevel.GetTopLevel(this) is { } top)
            {
                RequestFrame(top);
            }
            else
            {
                StopAnimating();
            }
        }

        private void StepTurn(TimeSpan now)
        {
            if (!_turning)
            {
                return;
            }

            double progress = (now - _turnStart) / _turnDuration;
            SetYaw(SceneCamera.Between(_turnFrom, _turnTo, _turnEasesOut ? Motion.EaseOut(progress) : Motion.EaseInOut(progress)));
            _turning = progress < 1;
        }

        private void StepInertia(TimeSpan elapsed)
        {
            if (SceneMotion.IsResting(_inertiaVelocity))
            {
                _inertiaVelocity = 0;
                return;
            }

            (double advance, double velocity) = SceneMotion.Inertia(_inertiaVelocity, elapsed);
            _inertiaVelocity = velocity;
            SetYaw(_yaw + advance);
        }

        private void StepHover(TimeSpan elapsed)
        {
            if (_hoverItem is not null)
            {
                _hoverAmounts.TryAdd(_hoverItem, 0);
            }

            foreach (string id in _hoverAmounts.Keys.ToList())
            {
                double amount = SceneMotion.HoverStep(_hoverAmounts[id], id == _hoverItem, elapsed);
                if (amount <= 0)
                {
                    _hoverAmounts.Remove(id);
                }
                else
                {
                    _hoverAmounts[id] = amount;
                }
            }

            if (_hoverTile is not null)
            {
                _shownTile = _hoverTile;
            }

            _tileAmount = SceneMotion.HoverStep(_tileAmount, _hoverTile is not null, elapsed);
            if (_tileAmount <= 0)
            {
                _shownTile = null;
            }
        }

        private void FinishAnimations()
        {
            if (_turning)
            {
                _turning = false;
                SetYaw(_turnTo);
            }

            _inertiaVelocity = 0;
            foreach (string id in _glides.Keys.ToList())
            {
                _glides[id] = _glides[id] with { OffsetX = 0, OffsetZ = 0 };
            }

            _projection = ProjectNow();
            StepHover(TimeSpan.FromSeconds(1));
            StopAnimating();
            InvalidateVisual();
        }

        private void StopAnimating()
        {
            _subscribed = false;
            _loopId++;
        }

        private void SetHover(string? item, (int Column, int Row)? tile)
        {
            _hoverItem = item;
            _hoverTile = tile;
            if (IsEffectivelyVisible)
            {
                ContinueHoverOfLastRender(item, tile);
                _keyboard.HoverItem = item;
                _keyboard.HoverTile = tile;
            }

            if (Motion.Enabled)
            {
                EnsureRunning();
            }
            else
            {
                StepHover(TimeSpan.FromSeconds(1));
            }

            InvalidateVisual();
        }

        private void ContinueHoverOfLastRender(string? item, (int Column, int Row)? tile)
        {
            if (item is not null && item == _keyboard.HoverItem)
            {
                _hoverAmounts.TryAdd(item, 1);
            }

            if (tile is not null && tile == _keyboard.HoverTile && _shownTile is null)
            {
                _shownTile = tile;
                _tileAmount = 1;
            }
        }

        public void SetYaw(double yaw)
        {
            _yaw = SceneCamera.Normalize(yaw);
            _projection = ProjectNow();
            _hoverItem = IsFocused && _keyboard.Cursor is { } cursor ? ItemOn(cursor) : null;
            _hoverTile = IsFocused && _hoverItem is null ? _keyboard.Cursor : null;
            YawChanged?.Invoke(_yaw);
            InvalidateVisual();
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new SceneAutomationPeer(this);

        protected override Size MeasureOverride(Size availableSize) =>
            new(
                double.IsInfinity(availableSize.Width) ? _scene.Height : availableSize.Width,
                double.IsInfinity(availableSize.Height) ? _scene.Height : availableSize.Height);

        public override void Render(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
            Rect bounds = _projection.Bounds;
            double width = Math.Max(1, Bounds.Width - (2 * Inset));
            double height = Math.Max(1, Bounds.Height - (2 * Inset));
            _scale = Math.Min(width / Math.Max(bounds.Width, 1e-6), height / Math.Max(bounds.Height, 1e-6));
            _offset = new Vector(
                (Bounds.Width / 2) - ((bounds.Left + (bounds.Width / 2)) * _scale),
                (Bounds.Height / 2) - ((bounds.Top + (bounds.Height / 2)) * _scale));

            bool marksDrawn = false;
            foreach (ScenePolygon polygon in _projection.Polygons)
            {
                if (!marksDrawn && polygon.ItemId is not null)
                {
                    DrawShadowsAndMarks(dc);
                    marksDrawn = true;
                }

                Color fill = Grade(polygon.ItemId is not null && _hoverAmounts.TryGetValue(polygon.ItemId, out double hover) ? Lighten(polygon.Fill, Motion.EaseInOut(hover)) : polygon.Fill);
                Geometry geometry = Geometry(polygon.Points);
                if (polygon.Opacity < 1)
                {
                    // No seam stroke on see-through faces: it would draw every edge darker than the face.
                    dc.DrawGeometry(Brush(Color.FromArgb((byte)Math.Round(polygon.Opacity * 255), fill.R, fill.G, fill.B)), null, geometry);
                    continue;
                }

                // Item faces get a soft top-to-bottom gradient for a painted look; the thin same-colour stroke only closes anti-aliasing seams.
                dc.DrawGeometry(polygon.Surface == SceneMaterial.Item ? Gradient(fill) : Brush(fill), Seam(fill), geometry);
                if (Texture(polygon.Surface) is { } texture)
                {
                    dc.DrawGeometry(texture, null, geometry);
                }
            }

            if (!marksDrawn)
            {
                DrawShadowsAndMarks(dc);
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_leftPress is { } press && !_dragging && SceneCamera.IsTurnDrag(e.GetPosition(this).X - press.X, e.GetPosition(this).Y - press.Y))
            {
                StartTurn(press.X);
            }

            if (_dragging)
            {
                TimeSpan now = Now;
                _dragSamples.Add((now, e.GetPosition(this).X));
                _dragSamples.RemoveAll(sample => now - sample.Time > SceneMotion.VelocityWindow * 2);
                SetYaw(SceneCamera.Dragged(_dragStartYaw, e.GetPosition(this).X - _dragStartX));
                return;
            }

            string? item = ItemAt(e.GetPosition(this));
            (int, int)? tile = item is null && _scene.AllowPick ? FreeTileAt(e.GetPosition(this)) : null;
            if (item != _hoverItem || tile != _hoverTile)
            {
                Cursor = item is not null || tile is not null ? HandCursor : null;
                ToolTip.SetTip(this, item is not null ? _itemsById[item].Label : null);
                SetHover(item, tile);
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
            if (kind == PointerUpdateKind.RightButtonPressed)
            {
                if (!_scene.AllowRotate)
                {
                    return;
                }

                e.Pointer.Capture(this);
                StartTurn(e.GetPosition(this).X);
                e.Handled = true;
            }
            else if (kind == PointerUpdateKind.LeftButtonPressed && _scene.AllowRotate)
            {
                e.Pointer.Capture(this);
                _leftPress = e.GetPosition(this);
            }

            if (kind == PointerUpdateKind.LeftButtonPressed && Focusable)
            {
                Focus();
            }
        }

        private void StartTurn(double x)
        {
            _turning = false;
            _inertiaVelocity = 0;
            _dragSamples.Clear();
            _dragSamples.Add((Now, x));
            _dragging = true;
            _dragStartX = x;
            _dragStartYaw = _yaw;
            Cursor = TurnCursor;
            ToolTip.SetTip(this, null);
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            _leftPress = null;
            if (_dragging)
            {
                _dragging = false;
                Cursor = null;
                if (Motion.Enabled)
                {
                    _inertiaVelocity = SceneMotion.ReleaseVelocity(_dragSamples, Now);
                    EnsureRunning();
                }
            }
        }

        protected override void OnGotFocus(FocusChangedEventArgs e)
        {
            base.OnGotFocus(e);
            _keyboard.Focused = true;
            if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional)
            {
                ShowCursor(_keyboard.Cursor ?? (_scene.Columns / 2, _scene.Rows / 2));
            }
        }

        protected override void OnLostFocus(FocusChangedEventArgs e)
        {
            base.OnLostFocus(e);
            if (IsEffectivelyVisible)
            {
                _keyboard.Focused = false;
                SetHover(null, null);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            (int Column, int Row) cursor = _keyboard.Cursor ?? (_scene.Columns / 2, _scene.Rows / 2);
            switch (e.Key)
            {
                case Key.Up or Key.Down or Key.Left or Key.Right:
                    ShowCursor(SceneMath.StepTile(_scene.Columns, _scene.Rows, _yaw, cursor, Direction(e.Key)));
                    break;
                case Key.Enter or Key.Space:
                    Activate(cursor);
                    break;
                case Key.Q or Key.E when _scene.AllowRotate:
                    TurnTo(SceneCamera.NextQuarter(TargetYaw, counterClockwise: e.Key == Key.Q));
                    break;
                default:
                    return;
            }

            e.Handled = true;
        }

        private static Vector Direction(Key key) => key switch
        {
            Key.Up => new Vector(0, -1),
            Key.Down => new Vector(0, 1),
            Key.Left => new Vector(-1, 0),
            _ => new Vector(1, 0),
        };

        private void ShowCursor((int Column, int Row) tile)
        {
            _keyboard.Cursor = tile;
            string? item = ItemOn(tile);
            ToolTip.SetTip(this, item is not null ? _itemsById[item].Label : null);
            SetHover(item, item is null ? tile : null);
        }

        private void Activate((int Column, int Row) tile)
        {
            if (ItemOn(tile) is { } item)
            {
                _raise(UiAction.Click(item));
            }
            else if (_scene.AllowPick)
            {
                RaisePick(tile);
            }
        }

        private string? ItemOn((int Column, int Row) tile) =>
            _scene.Items.FirstOrDefault(i => i.Column == tile.Column && i.Row == tile.Row)?.Id;

        private void RestoreKeyboardFocus()
        {
            if (_keyboard.Focused && Focusable && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null or Window or Visual { IsEffectivelyVisible: false })
            {
                Focus();
                if (_keyboard.Cursor is { } cursor)
                {
                    ShowCursor(cursor);
                }
            }
        }

        private void RaisePick((int Column, int Row) tile) =>
            _raise(new UiAction(_scene.Id, UiActionKind.Pick, null, new Dictionary<string, string>
            {
                ["column"] = tile.Column.ToString(CultureInfo.InvariantCulture),
                ["row"] = tile.Row.ToString(CultureInfo.InvariantCulture),
            }));

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (!_dragging)
            {
                SetHover(null, null);
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            PointerUpdateKind kind = e.InitialPressMouseButton switch
            {
                MouseButton.Right => PointerUpdateKind.RightButtonReleased,
                MouseButton.Left => PointerUpdateKind.LeftButtonReleased,
                _ => PointerUpdateKind.Other,
            };
            if (kind == PointerUpdateKind.RightButtonReleased)
            {
                if (_dragging)
                {
                    e.Pointer.Capture(null);
                    e.Handled = true;
                }

                return;
            }

            if (kind != PointerUpdateKind.LeftButtonReleased)
            {
                return;
            }

            bool turned = _dragging;
            if (_leftPress is not null)
            {
                e.Pointer.Capture(null);
            }

            if (turned)
            {
                return;
            }

            Point position = e.GetPosition(this);
            if (ItemAt(position) is { } item)
            {
                _raise(UiAction.Click(item));
            }
            else if (_scene.AllowPick && FreeTileAt(position) is { } tile)
            {
                RaisePick(tile);
            }
        }

        private void DrawShadowsAndMarks(DrawingContext dc)
        {
            if (!_scene.ShowGround)
            {
                return;
            }

            if (_projection.CastShadows.Count > 0)
            {
                // One translucent layer, so overlapping faces of the same object do not darken each other.
                using (dc.PushGeometryClip(Geometry(_projection.GroundOutline)))
                using (dc.PushOpacity(0.3))
                {
                    foreach (Point[] shadow in _projection.CastShadows)
                    {
                        dc.DrawGeometry(CastShadowBrush, null, Geometry(shadow));
                    }
                }
            }

            foreach (SceneShadow shadow in _projection.Shadows)
            {
                dc.DrawEllipse(ShadowBrush, null, Transform(shadow.Centre), shadow.RadiusX * _scale, shadow.RadiusY * _scale);
            }

            var selected = new Pen(Brushes.White, 2);
            foreach (UiSceneItem item in _scene.Items.Where(i => i.IsSelected))
            {
                dc.DrawGeometry(Brush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), selected, Tile(item.Column, item.Row));
            }

            if (_shownTile is { } hoveredTile)
            {
                dc.DrawGeometry(Brush(Color.FromArgb((byte)Math.Round(0x55 * Motion.EaseInOut(_tileAmount)), 0xFF, 0xFF, 0xFF)), null, Tile(hoveredTile.Column, hoveredTile.Row));
            }
        }

        private Geometry Tile(int column, int row) => Geometry(SceneMath.TileOutline(_scene.Columns, _scene.Rows, _yaw, column, row));

        private string? ItemAt(Point position)
        {
            // Topmost first: the polygons are in drawing order.
            for (int i = _projection.Polygons.Count - 1; i >= 0; i--)
            {
                ScenePolygon polygon = _projection.Polygons[i];
                if (polygon.ItemId is not null && Geometry(polygon.Points).FillContains(position))
                {
                    return polygon.ItemId;
                }
            }

            return null;
        }

        private (int Column, int Row)? FreeTileAt(Point position)
        {
            Point world = new((position.X - _offset.X) / _scale, (position.Y - _offset.Y) / _scale);
            return SceneMath.TileAt(_scene.Columns, _scene.Rows, _yaw, world) is { } tile && !_occupied.Contains(tile) ? tile : null;
        }

        private StreamGeometry Geometry(Point[] points)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext ctx = geometry.Open())
            {
                ctx.BeginFigure(Transform(points[0]), isFilled: true);
                for (int i = 1; i < points.Length; i++)
                {
                    ctx.LineTo(Transform(points[i]));
                }

                ctx.EndFigure(isClosed: true);
            }

            return geometry;
        }

        private Point Transform(Point p) => new((p.X * _scale) + _offset.X, (p.Y * _scale) + _offset.Y);

        // Green colour grade: a touch more green, cooler blue and lifted shadows towards moss, like a forest film look.
        private static Color Grade(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double lift = 0.05 * (1 - ((r + g + b) / 3));
            r = (r * 0.9) + (lift * 0.4);
            g = (g * 0.97) + (lift * 1.0) + 0.006;
            b = (b * 0.9) + (lift * 0.55);
            return Color.FromRgb(Byte(r), Byte(g), Byte(b));

            static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v * 255), 0, 255);
        }

        private IBrush? Texture(SceneMaterial surface)
        {
            WriteableBitmap? texture = surface switch
            {
                SceneMaterial.Item => FoliageTexture,
                SceneMaterial.Grass => GrassTexture,
                SceneMaterial.Soil => SoilTexture,
                _ => null,
            };
            if (texture is null)
            {
                return null;
            }

            // The texture tile follows the zoom so the grain keeps its size relative to the world, within readable limits.
            double tile = Math.Clamp(_scale * 0.9, 24, 96);
            if (!_scaledTextures.TryGetValue(surface, out ImageBrush? scaled) || Math.Abs(scaled.DestinationRect.Rect.Width - tile) > 0.5)
            {
                scaled = new ImageBrush(texture)
                {
                    TileMode = TileMode.Tile,
                    Stretch = Stretch.Fill,
                    DestinationRect = new RelativeRect(0, 0, tile, tile, RelativeUnit.Absolute),
                };
                _scaledTextures[surface] = scaled;
            }

            return scaled;
        }

        // Procedural textures: a deterministic noise pattern drawn once into a small tiled bitmap.
        private static WriteableBitmap CreateTexture(int seed, Action<Random, byte[], int> paint)
        {
            const int size = 64;
            byte[] pixels = new byte[size * size * 4];
            paint(new Random(seed), pixels, size);
            var bitmap = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using ILockedFramebuffer buffer = bitmap.Lock();
            for (int row = 0; row < size; row++)
            {
                Marshal.Copy(pixels, row * size * 4, buffer.Address + (row * buffer.RowBytes), size * 4);
            }

            return bitmap;
        }

        // Soft blotches of light and dark, like leaf clusters and bark grain.
        private static void PaintFoliage(Random random, byte[] pixels, int size)
        {
            for (int i = 0; i < 70; i++)
            {
                Blot(pixels, size, random.Next(size), random.Next(size), 1.5 + (random.NextDouble() * 3), random.Next(2) == 0, 0.07 + (random.NextDouble() * 0.07));
            }
        }

        // Short slanted strokes, like blades of grass seen from above.
        private static void PaintGrass(Random random, byte[] pixels, int size)
        {
            for (int i = 0; i < 160; i++)
            {
                int x = random.Next(size), y = random.Next(size), length = 2 + random.Next(4);
                bool light = random.Next(3) > 0;
                double alpha = 0.08 + (random.NextDouble() * 0.1);
                for (int k = 0; k < length; k++)
                {
                    Pixel(pixels, size, x + (k / 2), y - k, light, alpha);
                }
            }
        }

        // Grainy specks and a few larger crumbs, like soil.
        private static void PaintSoil(Random random, byte[] pixels, int size)
        {
            for (int i = 0; i < 260; i++)
            {
                Pixel(pixels, size, random.Next(size), random.Next(size), random.Next(2) == 0, 0.06 + (random.NextDouble() * 0.12));
            }

            for (int i = 0; i < 14; i++)
            {
                Blot(pixels, size, random.Next(size), random.Next(size), 1 + random.NextDouble(), false, 0.14);
            }
        }

        private static void Blot(byte[] pixels, int size, int cx, int cy, double radius, bool light, double alpha)
        {
            int r = (int)Math.Ceiling(radius);
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    double d = Math.Sqrt((dx * dx) + (dy * dy)) / radius;
                    if (d < 1)
                    {
                        Pixel(pixels, size, cx + dx, cy + dy, light, alpha * (1 - (d * d)));
                    }
                }
            }
        }

        // Blends a premultiplied white or black dot into the wrapping texture.
        private static void Pixel(byte[] pixels, int size, int x, int y, bool light, double alpha)
        {
            int i = ((((y % size) + size) % size * size) + (((x % size) + size) % size)) * 4;
            double a = pixels[i + 3] / 255.0;
            double outA = alpha + (a * (1 - alpha));
            double value = light ? 255 * alpha : 0;
            for (int c = 0; c < 3; c++)
            {
                pixels[i + c] = (byte)Math.Clamp(value + (pixels[i + c] * (1 - alpha)), 0, 255);
            }

            pixels[i + 3] = (byte)Math.Clamp(outA * 255, 0, 255);
        }

        private static Color Lighten(Color c, double amount)
        {
            int lift = (int)Math.Round(28 * amount);
            return Color.FromRgb((byte)Math.Min(255, c.R + lift), (byte)Math.Min(255, c.G + lift), (byte)Math.Min(255, c.B + lift));
        }

        private Pen Seam(Color fill)
        {
            if (!_seams.TryGetValue(fill, out Pen? pen))
            {
                pen = new Pen(Brush(fill), 0.5, lineJoin: PenLineJoin.Round);
                _seams[fill] = pen;
            }

            return pen;
        }

        private IBrush Gradient(Color fill)
        {
            if (!_gradients.TryGetValue(fill, out IBrush? brush))
            {
                Color top = Color.FromRgb((byte)Math.Min(255, fill.R * 1.07), (byte)Math.Min(255, fill.G * 1.07), (byte)Math.Min(255, fill.B * 1.07));
                Color bottom = Color.FromRgb((byte)(fill.R * 0.9), (byte)(fill.G * 0.9), (byte)(fill.B * 0.9));
                brush = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(top, 0), new GradientStop(bottom, 1) },
                }.ToImmutable();
                _gradients[fill] = brush;
            }

            return brush;
        }

        private IBrush Brush(Color colour)
        {
            if (!_brushes.TryGetValue(colour, out IBrush? brush))
            {
                brush = new ImmutableSolidColorBrush(colour);
                _brushes[colour] = brush;
            }

            return brush;
        }
    }

    private sealed class SceneAutomationPeer(Control owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(SceneElement);
    }
}
