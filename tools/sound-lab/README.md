# Sound lab

A small page for designing the game's sounds by ear. Bagger has no sound files: every sound is synthesized in
C# by `Bagger.Core.Audio.SoundSynth` from a few numbers (`SynthParameters`). The lab plays those numbers
exactly as the game does, with a slider for each, and writes the C# to paste back into the game.

It is a developer tool: it is not part of the game build, the release or the website.

## Use it

1. Open `tools/sound-lab/index.html` in a browser (double-click it, or `file://…/tools/sound-lab/index.html`).
   No server and no build are needed.
2. Pick a sound and move its sliders. Releasing a slider plays the sound. **Play** (or the keys `1`–`9`)
   plays it again. The waveform preview and the length update as you go.
3. When it sounds right, copy the C# from the bottom of the page. Each line replaces the property of the same
   name in the file named in the comment above it (e.g. `Click` in `src/Bagger.Core/Audio/MenuSounds.cs`).
4. Hear it in the game: `dotnet run --project src/Bagger.Web`, then <http://localhost:5080>.
5. Update the same values in `tools/sound-lab/sounds.js`, so the lab starts from what the game plays now
   (a browser test fails until they match, see below), and commit.

Your slider settings are saved in the browser's `localStorage` (key `bagger.soundLab`), so you can close the
page and continue later. **Reset** goes back to the values in `sounds.js` for one sound, **Reset all** for
every sound.

### The parameters

| Parameter | Meaning |
|---|---|
| `waveform` | Sine (pure), Triangle (soft), Square (hollow, buzzy), Sawtooth (bright, buzzy), Noise (no pitch) |
| `frequency`, `endFrequency` | Pitch at the start and at the end in Hz; the pitch glides between them. Equal for a steady tone |
| `attack`, `hold`, `release` | Loudness over time: rise from silence, full level, fall to silence. Together they are the length |
| `noise` | Share of white noise mixed into the tone, 0 to 1. A little gives a "mechanical" edge |
| `gain` | Peak level, 0 to 1 |
| `seed` | Picks the noise pattern. The same seed always gives the same samples |
| `lowPass` | Cutoff of a low-pass filter in Hz (0 = none): softens bright waveforms and turns hiss into rumble, 12 dB per octave above it |
| `pulse`, `pulseDepth` | Loudness pulses per second, and how far the level drops between two (0 = steady, 1 = to silence): the chug of an engine, the clatter of tracks |

The machine's looped sounds (`MachineSounds`: engine, hydraulics, relief, tracks, tyres) are one second long
(`hold` 1000 ms, no `attack` or `release`) with whole numbers of periods (`frequency`) and pulses per second, so
they loop without a click; a unit test checks this. The lab plays one second of them. In the game their pitch and
gain change while they play: that tuning (idle and full pitch, gains, how fast the engine revs) is component data,
e.g. `EngineSound` on the house in `src/Bagger.Core/Excavators/BuiltInParts.cs`.

Tips: high pitches (above about 2 kHz) and Square or Sawtooth waves sound sharp, especially on laptop
speakers; Sine and Triangle at a few hundred Hz sound softer. A short `attack` (about 1 ms) avoids a click at
the start. The master volume only affects the lab.

## Add a sound

When a new sound is synthesized with `SynthParameters` in C# (e.g. an engine or a hydraulics sound):

1. Add an entry to `LAB_SOUNDS` in `sounds.js`: `csharp` is the property holding its parameters
   (`"Class.Property"`, e.g. `"EngineSounds.Idle"`), plus a `label`, the property's `description` and the
   `params` with the values from C#.
2. Add the same property to the map in `tests/Bagger.E2E/SoundLabTests.cs`.

The browser test `SoundLabTests` checks every entry: its values must equal the C# ones, and the lab must render
the same samples as `SoundSynth.Render`. So the lab never silently drifts from the game.

## When the synthesizer changes

`synth.js` is a line-by-line port of `SoundSynth.Render` and `Envelope.LevelAt`. When `SoundSynth` or
`SynthParameters` gain a feature:

- port the change to `synth.js`;
- add a control for each new parameter in `CONTROLS` in `lab.js`, and include it in the generated C#
  (`writeCSharp` in `lab.js`);
- add the new parameter to the comparison in `SoundLabTests`.

`SoundLabTests` fails as long as the port and the C# code disagree.

## Files

| File | Purpose |
|---|---|
| `index.html`, `lab.css` | The page |
| `lab.js` | Sliders, playback (Web Audio), waveform preview, generated C# |
| `synth.js` | The port of `SoundSynth` |
| `sounds.js` | The sounds and their values from the C# code |

The scripts are classic scripts, not ES modules, because browsers refuse module imports on `file://` pages.
No npm, no build step, no third-party requests.
