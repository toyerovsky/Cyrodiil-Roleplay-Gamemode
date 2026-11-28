using System.Numerics;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Sounds;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Fishing;

// What the angler alone hears of the line: the strike, the reel's ratchet while the server has it reeling a resting fish
// and its drag while a fish takes line, both higher the tighter the line, the fish diving, a rope creaking over them
// while the line is forced or in the red, each twitch of the bait by what it came to, and each catch once. A rare catch
// also glows in the hand.
[Service]
internal sealed partial class AnglerCues(ISounds sounds, IVisualEffects effects)
{
    private const string Sounds = "/Game/WwiseAudio/";
    // The reel's pitch at a slack line, and how much higher it is at the tension that snaps it.
    private const float SlackPitch = 0.9f;
    private const float TautPitchRise = 0.4f;
    private const float PitchStep = 0.01f;
    // A rope stretching, 2.4 to 2.85 s long: begun again just before it ends.
    private const string AlarmSound = Sounds + "Game_Object/Trap/obj_trp_rope_stretch.obj_trp_rope_stretch";
    private const float AlarmEverySeconds = 2.3f;
    // The speech wheel's rollover, a ting at 2.8 kHz gone in 0.1 s, and a book put down, a thud under 600 Hz as loud.
    private const string TwitchGoodSound = Sounds + "Interface/Global/ui_glb_speech_rollover.ui_glb_speech_rollover";
    private const string TwitchBadSound = Sounds + "Interface/Pickup/ui_itm_pickup_book_down.ui_itm_pickup_book_down";
    private const string CatchSound = Sounds + "Interface/Pickup/ui_itm_pickup_ingredient_up.ui_itm_pickup_ingredient_up";
    private const string RareSound = Sounds + "Interface/HUD/Redesign/ui_hud_area_new.ui_hud_area_new";
    private const string LevelSound = Sounds + "Interface/HUD/Redesign/ui_hud_skill_increase.ui_hud_skill_increase";
    private const string Glow = "/Game/Art/FX/Environment/NS_Dynamic_ObjectGlow.NS_Dynamic_ObjectGlow";
    private const float GlowScale = 0.5f;
    private const float GlowSeconds = 3f;
    private const float FadeSeconds = 0.15f;

    private SoundFileHandle _reel = SoundFileHandle.None;
    private ReelNoise _reelNoise = ReelNoise.Silent;
    private float _reelPitch = SlackPitch;
    private LinePull? _pull;
    private SoundHandle? _alarm;
    private float _alarmPlayedAt = float.NegativeInfinity;
    // The last outcome heard, or null until the first view of this fishing says where the count stands.
    private int? _heard;
    // The level the last outcome heard brought, if any: letting the catch go may bring one after.
    private int? _heardLevel;
    private bool _fighting;
    // The twitches of the cast as last told, or null until this fishing is told of them first.
    private int? _twitches;

    public void Begin(AnglerView? view)
    {
        _heard = view is null ? null : view.Outcome?.Number ?? 0;
        _heardLevel = view?.Outcome?.LevelUp;
        _fighting = view is { Stage: LineStage.Fight };
        _twitches = null;
    }

    // The hook going in and each outcome once: a fight or an outcome already there when the fishing began is not heard.
    public void Hear(AnglerView view, Vector3 at, Vector3 hand)
    {
        var hooked = view.Stage == LineStage.Fight && !_fighting;
        _fighting = view.Stage == LineStage.Fight;
        if (_heard is not { } heard)
        {
            _heard = view.Outcome?.Number ?? 0;
            _heardLevel = view.Outcome?.LevelUp;
            return;
        }

        if (hooked)
            sounds.PlayFile(FishingSounds.Strike, new SoundSettings { Volume = FishingSounds.CueVolume });

        if (view.Outcome is not { } outcome)
            return;

        if (outcome.Number <= heard)
        {
            // The same catch again, let go: it may have reached a level the catch itself did not.
            if (outcome.Number == heard && outcome.LevelUp is { } level && level != _heardLevel)
            {
                _heardLevel = level;
                sounds.PlayAt(LevelSound, at);
            }

            return;
        }

        _heard = outcome.Number;
        _heardLevel = outcome.LevelUp;
        if (SoundOf(outcome.Kind) is { } sound)
            sounds.PlayAt(sound, at);
        if (outcome.Rare)
        {
            sounds.PlayAt(RareSound, at);
            effects.Play(Glow, hand, Vector3.Zero, GlowScale, GlowSeconds);
        }

        if (outcome.LevelUp is not null)
            sounds.PlayAt(LevelSound, at);
    }

    // Each twitch of the bait once, by whether it helped. The count starts over with a cast, and the first told is only kept.
    public void HearTwitch(int count, bool helped, Vector3 at)
    {
        if (_twitches is { } before && count > before)
            sounds.PlayAt(helped ? TwitchGoodSound : TwitchBadSound, at);
        _twitches = count;
    }

    public void Keep(AnglerView? view, Vector3 at, float now)
    {
        var fight = view is { Stage: LineStage.Fight, Fight: { } held } ? held : null;
        var strained = fight is { TensionWarn: > 0f } line && (IsForced(line) || line.Tension >= line.TensionWarn);
        Alarm(strained, at, now);
        Reel(NoiseOf(fight), PitchOf(fight));
        Dive(fight?.Pull);
    }

    // Reeling into a run, heard from its first moment, which the server still lets pass.
    private static bool IsForced(AnglerFight line) => line.Reeling && line.Pull switch
    {
        LinePull.Left or LinePull.Right or LinePull.Away => true,
        LinePull.Rest => false,
    };

    public void End()
    {
        Reel(ReelNoise.Silent, SlackPitch);
        Alarm(sounding: false, Vector3.Zero, float.NegativeInfinity);
        _pull = null;
        _heard = null;
        _heardLevel = null;
        _fighting = false;
        _twitches = null;
    }

    // Begun again on its beat, and faded out once the line is neither forced nor in the red.
    private void Alarm(bool sounding, Vector3 at, float now)
    {
        if (!sounding)
        {
            if (_alarm is { } last)
                sounds.Stop(last, FadeSeconds);
            _alarm = null;
            return;
        }

        if (_alarm is { } playing)
        {
            if (now - _alarmPlayedAt < AlarmEverySeconds)
                return;

            sounds.Stop(playing, FadeSeconds);
        }

        _alarm = sounds.PlayAt(AlarmSound, at);
        _alarmPlayedAt = now;
    }

    // A loop for each noise: another one fades the last out, the same one only follows the tension.
    private void Reel(ReelNoise noise, float pitch)
    {
        if (noise != _reelNoise)
        {
            sounds.Stop(_reel, FadeSeconds);
            _reelNoise = noise;
            _reelPitch = pitch;
            _reel = ReelSoundOf(noise) is { } sound
                ? sounds.PlayFile(sound, new SoundSettings { Volume = FishingSounds.ReelVolume, Pitch = pitch, Loops = true, FadeInSeconds = FadeSeconds })
                : SoundFileHandle.None;
            return;
        }

        if (Math.Abs(pitch - _reelPitch) < PitchStep)
            return;

        _reelPitch = pitch;
        sounds.SetPitch(_reel, pitch);
    }

    private static float PitchOf(AnglerFight? fight) =>
        SlackPitch + TautPitchRise * Math.Clamp(fight?.Tension ?? 0f, 0f, 1f);

    // The fish turning down heard once as it turns.
    private void Dive(LinePull? pull)
    {
        if (pull == LinePull.Away && _pull is not null and not LinePull.Away)
            sounds.PlayFile(FishingSounds.Dive, new SoundSettings { Volume = FishingSounds.CueVolume });
        _pull = pull;
    }

    // A run the rod leans against takes no line.
    private static ReelNoise NoiseOf(AnglerFight? fight) => fight switch
    {
        null => ReelNoise.Silent,
        { Pull: LinePull.Left, Lean: 1, Reeling: false } or { Pull: LinePull.Right, Lean: -1, Reeling: false } => ReelNoise.Silent,
        { Pull: LinePull.Left or LinePull.Right or LinePull.Away } => ReelNoise.Drag,
        { Pull: LinePull.Rest, Reeling: true } => ReelNoise.Ratchet,
        { Pull: LinePull.Rest, Reeling: false } => ReelNoise.Silent,
    };

    private static string? ReelSoundOf(ReelNoise noise) => noise switch
    {
        ReelNoise.Silent => null,
        ReelNoise.Ratchet => FishingSounds.ReelRatchet,
        ReelNoise.Drag => FishingSounds.ReelDrag,
    };

    private static string? SoundOf(LineOutcome kind) => kind switch
    {
        LineOutcome.Caught or LineOutcome.Found => CatchSound,
        // The snap is heard with its splash, by everyone near.
        LineOutcome.LostSnapped => null,
        LineOutcome.Released or LineOutcome.LostEarly or LineOutcome.LostNibble or LineOutcome.LostLate or LineOutcome.LostSlack
            or LineOutcome.LostRunaway => null,
    };
}
