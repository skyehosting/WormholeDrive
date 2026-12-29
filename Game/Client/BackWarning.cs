using HarmonyLib;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Shared.SystemNotification;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.Screens;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Warns the player whose ship flies towards the back of an opening, in time to turn round (<see cref="BackAlarm"/>): one sign at the
/// top of the screen (<see cref="DangerScreen"/>) that stays for as long as the danger does. Only on this PC; it changes nothing about the flight.
/// </summary>
internal sealed class BackWarning(Session session) : IDisposable
{
    private readonly BackAlarm _alarm = new();
    private DangerSignModel? _model;
    private IDisposable? _screen;
    private double _offAt;
    private bool _plain;

    /// <summary>What it does now: whether the player is warned, how far off the danger is, and whether the sign is on their screen.</summary>
    public (bool On, double Metres, bool Shown) Now => (_alarm.On, _alarm.Metres, _screen != null);

    /// <param name="ship">What the player flies: a ship, or themself. Null for nobody to warn: they are in a tunnel, or have it turned off.</param>
    /// <param name="openings">Those that have a back to go into, and how old each is.</param>
    public void Tick(double now, Entity? ship, IEnumerable<(MouthView View, MouthCycle Cycle, double Age)> openings)
    {
        bool was = _alarm.On;
        if (ship == null || ship.Gone() || !ServerRules.Backs || ShipWay.Of(ship) is not { } way)
            _alarm.Stop();
        else
        {
            double lead = Braking.Lead(way.Velocity.Length(), way.Braking);
            _alarm.Step(now, Courses(way, openings), lead);
            if (_alarm.On && !was)
                Log.Write($"Back warning: on, {_alarm.Metres:0} m before the back of a wormhole at {way.Velocity.Length():0} m/s ({lead:0.0} s are needed, it brakes at {way.Braking:0.0} m/s²).");
        }
        if (was && !_alarm.On)
        {
            _offAt = now;
            Log.Write("Back warning: off.");
        }
        Show(now, !was && _alarm.On);
    }

    private static IEnumerable<BackCourse> Courses(ShipWay way, IEnumerable<(MouthView View, MouthCycle Cycle, double Age)> openings)
    {
        foreach ((MouthView view, MouthCycle cycle, double age) in openings)
            if (BackCourse.Of(way.Middle - view.Stands, way.Velocity, view.Inwards, view.Radius, way.Reach) is { } course && cycle.Admits(age + course.Seconds, 0))
                yield return course; // (one that will have closed by then is no danger)
    }

    private void Show(double now, bool comes)
    {
        if (_alarm.On)
        {
            if (_screen == null && (comes || !_plain))
                Open(comes);
            _model?.Tell(true, _alarm.Urgency, _alarm.Metres);
        }
        else if (_screen != null)
        {
            _model?.Tell(false, _alarm.Urgency, _alarm.Metres);
            if (now - _offAt > DangerSign.Goes + 0.3 || now < _offAt)
                Close();
        }
    }

    private void Open(bool comes)
    {
        if (session.Get<InGameUI>() is not { } ui)
            return;
        try
        {
            if (!_plain && Screens(ui) is { } screens)
            {
                var model = new DangerSignModel();
                IObservableDisposable screen = screens.CreateScreen<DangerScreen>(model, showCursor: false, ScreenLayer.Bottom);
                // (The game closes them all when it changes over to something else: the next danger opens one anew.)
                screen.OnDisposed += _ => { if (_model == model) (_screen, _model) = (null, null); };
                (_screen, _model) = (screen, model);
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Back warning: its sign can't be shown, a line of text takes its place: {ex.Message}");
        }
        _plain = true;
        if (comes)
            ui.DisplayNotification(new NotificationViewModel("Danger!", DangerSignModel.Line(_alarm.Metres), TimeSpan.FromSeconds(6)));
    }

    /// <summary>What makes the game's own screens.</summary>
    private static SharedUIComponent? Screens(InGameUI ui) => AccessTools.Field(ui.GetType(), "_sharedUI")?.GetValue(ui) as SharedUIComponent;

    private void Close()
    {
        IDisposable? screen = _screen;
        (_screen, _model) = (null, null);
        screen?.Dispose();
    }

    public void Dispose() => Close();
}
