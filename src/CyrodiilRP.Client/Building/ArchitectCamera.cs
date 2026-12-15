using System.Diagnostics;
using System.Numerics;
using OblivionMP.SDK;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Camera;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// Architect mode's view, in place of the game's camera (ICamera.Set): it looks down at a point on the ground from a
// distance, which WASD moves, the right mouse button turns round and tilts and the wheel brings nearer. The point stays
// over the plot, or near where marking began. Looking around (V), it turns in place where it stands instead, as a first
// person's eyes do, up and down as far as straight, and WASD flies it where it looks: for building inside. The player's
// own view (B) gives the game its camera back until B again. Update thread only.
[Service]
internal sealed partial class ArchitectCamera(ICamera camera, ILocalProps props, BuildingProps building, IPlayers players, ILogger logger)
{
    private const float GlideSeconds = 0.6f;

    // Degrees above the horizon, negative looks down.
    private const float StartPitch = -55f;
    private const float LeastPitch = -85f;
    private const float MostPitch = -10f;

    // From the point looked at, in centimetres.
    private const float LeastDistance = 300f;
    private const float MostDistance = 8000f;
    private const float MarkingDistance = 2500f;

    // From the character in a home, in centimetres.
    private const float HomeDistance = 900f;

    // A plot is seen whole from its longer side and a fifth more.
    private const float PlotView = 1.2f;

    // How much nearer or further one notch of the wheel brings the view.
    private const float ZoomStep = 1.15f;

    private const float DegreesPerPixel = 0.25f;

    // How far WASD moves the point in a second, as a share of the distance, so a far view moves faster.
    private const float PanPerSecond = 0.9f;

    // A frame longer than this (a hitch) moves the view as if it were this long.
    private const double MostFrameSeconds = 0.1;

    // How far past the plot's edge the point may go, and from where marking began, in centimetres.
    private const float PlotMargin = 1000f;
    private const float MarkingReach = 12000f;

    private const float Reach = 20_000f;
    private const float FallbackAhead = 1000f;

    // Looking around: how far up and down the view tilts, how fast WASD flies it and how far a notch of the wheel moves it,
    // in centimetres, and where it looks at, ahead of itself.
    private const float MostLookPitch = 89f;
    private const float FlyPerSecond = 900f;
    private const float FlyPerNotch = 150f;
    private const float LookAhead = 1000f;

    private bool _active;
    private bool _playerView;
    private long _plotId;
    private Vector3 _focus;
    private Vector3 _home;
    private float _yaw;
    private float _pitch;
    private float _distance;
    private Vector2 _pan;
    private long _lastTick;

    // Looking around: where the view stands, turning in place.
    private bool _looking;
    private Vector3 _eye;

    // Raised after the view moved, so what the mouse carries follows it.
    public event Action? Moved;

    // The view over the plot is on, not the player's own.
    public bool IsActive => _active && !_playerView;

    // From the point looked at, in centimetres.
    public float Distance => _distance;

    // Where the view stands.
    public Vector3 Position => _looking ? _eye : _focus - new CameraLook(_pitch, _yaw).Forward * _distance;

    // The view turns in place where it stands (V), not round a point on the ground.
    public bool LooksAround => _looking;

    // Ahead on the ground, as the view looks.
    public Vector3 Ahead => new CameraLook(0f, _yaw).Ahead;

    // Over the plot, or (0) where the player looks while choosing or marking one. Already open, choosing or marking keeps
    // the view where it is.
    public void Begin(long plotId)
    {
        if (plotId == 0 && _active)
        {
            _plotId = 0;
            _home = _focus;
            return;
        }

        _plotId = plotId;
        _playerView = false;
        _looking = false;
        _yaw = camera.Look?.Yaw ?? 0f;
        _pitch = StartPitch;
        _pan = Vector2.Zero;
        if (plotId != 0 && building.IsHome(plotId) && players.LocalMainCharacter is { } me)
        {
            // A home has no tiles: the view starts over the character inside and roams round them as while marking
            _focus = me.Position;
            _distance = HomeDistance;
        }
        else if (plotId != 0 && building.TryFindPlot(plotId, out var plot))
        {
            _focus = plot.Center with { Z = plot.GroundZ };
            _distance = Math.Clamp(Math.Max(plot.MaxX - plot.MinX, plot.MaxY - plot.MinY) * PlotView, LeastDistance, MostDistance);
        }
        else if (TryFindWhereThePlayerLooks(out var looked))
        {
            _focus = looked;
            _distance = MarkingDistance;
        }
        else
        {
            logger.LogWarning("[CyrodiilRP] Architect mode found nothing the player looks at to mark a plot from, so the game's camera stays.");
            End();
            return;
        }

        _home = _focus;
        _active = true;
        Place(GlideSeconds);
    }

    public void End()
    {
        if (!_active)
            return;

        _active = false;
        _playerView = false;
        _pan = Vector2.Zero;
        camera.Reset(GlideSeconds);
    }

    // The game's own camera, where the player walks and looks as ever, and back to the view over the plot.
    public void UsePlayerView(bool playerView)
    {
        if (!_active || _playerView == playerView)
            return;

        _playerView = playerView;
        _pan = Vector2.Zero;
        if (playerView)
            camera.Reset(GlideSeconds);
        else
            Place(GlideSeconds);
    }

    // Turning in place where the view stands, or round the point it looks at again: the view stays as it was, a point the
    // usual distance ahead of it becomes the point it turns round, its tilt held to what looking down allows.
    public void LookAround(bool looking)
    {
        if (!IsActive || _looking == looking)
            return;

        if (looking)
        {
            _eye = Position;
            _looking = true;
            Place(0f);
            return;
        }

        _looking = false;
        _pitch = Math.Clamp(_pitch, LeastPitch, MostPitch);
        _focus = Hold(_eye + new CameraLook(_pitch, _yaw).Forward * _distance);
        Place(GlideSeconds);
    }

    // The view goes along with what is carried, by as much as it moved: Shift held on the gizmo.
    public void Carry(Vector3 by)
    {
        if (!IsActive || by == Vector3.Zero)
            return;

        if (_looking)
            _eye += by;
        else
            _focus = Hold(_focus + by);
        Place(0f);
    }

    // The WASD held: forward (1) or back (-1), right (1) or left (-1), 0 for none.
    public void Pan(int forward, int right) => _pan = new Vector2(Math.Sign(forward), Math.Sign(right));

    // The right mouse button dragged, in pixels: across turns round the point, up and down tilts.
    public void Orbit(float across, float down)
    {
        if (!IsActive)
            return;

        _yaw = (_yaw + across * DegreesPerPixel) % 360f;
        _pitch = _looking
            ? Math.Clamp(_pitch - down * DegreesPerPixel, -MostLookPitch, MostLookPitch)
            : Math.Clamp(_pitch - down * DegreesPerPixel, LeastPitch, MostPitch);
        Place(0f);
    }

    // Notches of the wheel: positive, rolled towards the player, takes the view further away.
    public void Zoom(int notches)
    {
        if (!IsActive || notches == 0)
            return;

        if (_looking)
        {
            _eye = HoldEye(_eye - new CameraLook(_pitch, _yaw).Forward * (notches * FlyPerNotch));
            Place(0f);
            return;
        }

        _distance = Math.Clamp(_distance * MathF.Pow(ZoomStep, notches), LeastDistance, MostDistance);
        Place(0f);
    }

    // The view glides to look at a point of the plot, from as far and as turned as it was: a piece found in the list.
    public void LookAt(Vector3 point)
    {
        if (!IsActive)
            return;

        if (_looking)
            _eye = HoldEye(point - new CameraLook(_pitch, _yaw).Forward * _distance);
        else
            _focus = Hold(point);
        Place(GlideSeconds);
    }

    private void Update()
    {
        if (!IsActive)
        {
            _lastTick = 0;
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var seconds = _lastTick == 0 ? 0f : (float)Math.Min(Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds, MostFrameSeconds);
        _lastTick = now;
        if (_pan != Vector2.Zero && seconds > 0f && _looking)
        {
            var flying = new CameraLook(_pitch, _yaw);
            _eye = HoldEye(_eye + (flying.Forward * _pan.X + flying.Right * _pan.Y) * (FlyPerSecond * seconds));
            Place(0f);
            return;
        }

        if (_pan != Vector2.Zero && seconds > 0f)
        {
            var look = new CameraLook(0f, _yaw);
            var by = (look.Ahead * _pan.X + look.Right * _pan.Y) * (_distance * PanPerSecond * seconds);
            _focus = Hold(_focus + by);
            Place(0f);
            return;
        }

        // A load took the camera away
        if (!camera.IsSet)
            Place(0f);
    }

    private void Place(float glideSeconds)
    {
        var forward = new CameraLook(_pitch, _yaw).Forward;
        var placed = _looking ? camera.Set(_eye, _eye + forward * LookAhead, glideSeconds) : camera.Set(_focus - forward * _distance, _focus, glideSeconds);
        if (placed)
            Moved?.Invoke();
    }

    // Looking around, the view stays over the plot and its margin as the point it turns round does.
    private Vector3 HoldEye(Vector3 eye)
    {
        var held = Hold(eye);
        return eye with { X = held.X, Y = held.Y };
    }

    private Vector3 Hold(Vector3 focus)
    {
        if (_plotId != 0 && !building.IsHome(_plotId) && building.TryFindPlot(_plotId, out var plot))
        {
            return focus with
            {
                X = Math.Clamp(focus.X, plot.MinX - PlotMargin, plot.MaxX + PlotMargin),
                Y = Math.Clamp(focus.Y, plot.MinY - PlotMargin, plot.MaxY + PlotMargin),
            };
        }

        var away = new Vector2(focus.X - _home.X, focus.Y - _home.Y);
        if (away.Length() <= MarkingReach)
            return focus;

        var held = Vector2.Normalize(away) * MarkingReach;
        return focus with { X = _home.X + held.X, Y = _home.Y + held.Y };
    }

    private bool TryFindWhereThePlayerLooks(out Vector3 point)
    {
        point = default;
        if (!props.TryTraceScreen(0.5f, 0.5f, Reach, out var view))
            return false;

        point = view.Hit == ScreenHit.Nothing ? view.Origin + view.Direction * FallbackAhead : view.Location;
        return true;
    }
}
