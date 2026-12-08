// The sounds the lab offers, with the values that are in the C# code today. To tune a new sound, add an entry
// here and to the map in tests/Bagger.E2E/SoundLabTests.cs (which checks that these values match the C# ones).
//
//   csharp:      the C# property holding the SynthParameters ("Class.Property"); the lab writes C# for it
//   label:       heading in the lab
//   description: the property's XML doc summary (also written into the generated C#)
//   params:      SynthParameters, times in seconds:
//                waveform ('Sine', 'Square', 'Triangle', 'Sawtooth', 'Noise'), frequency and endFrequency (Hz),
//                attack, hold, release (s), noise (0..1), gain (0..1), seed (uint)

globalThis.LAB_SOUNDS = [
  {
    csharp: 'MenuSounds.Tick',
    label: 'Menu: tick (focus moves)',
    description: 'A bright, very short blip.',
    params: { waveform: 'Triangle', frequency: 2200, endFrequency: 1700, attack: 0.001, hold: 0.004, release: 0.03, noise: 0.05, gain: 0.35, seed: 1 },
  },
  {
    csharp: 'MenuSounds.Click',
    label: 'Menu: click (confirm)',
    description: 'A short click with a falling pitch and a little noise for the "mechanical" edge.',
    params: { waveform: 'Square', frequency: 1100, endFrequency: 650, attack: 0.001, hold: 0.006, release: 0.045, noise: 0.25, gain: 0.3, seed: 2 },
  },
  {
    csharp: 'MenuSounds.BackClick',
    label: 'Menu: back click',
    description: 'The same click about an octave lower.',
    params: { waveform: 'Square', frequency: 550, endFrequency: 320, attack: 0.001, hold: 0.006, release: 0.045, noise: 0.25, gain: 0.3, seed: 3 },
  },
];
