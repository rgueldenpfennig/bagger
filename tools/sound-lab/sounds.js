// The sounds the lab offers, with the values that are in the C# code today. To tune a new sound, add an entry
// here and to the map in tests/Bagger.E2E/SoundLabTests.cs (which checks that these values match the C# ones).
//
//   csharp:      the C# property holding the SynthParameters ("Class.Property"); the lab writes C# for it
//   label:       heading in the lab
//   description: the property's XML doc summary (also written into the generated C#)
//   params:      SynthParameters, times in seconds:
//                waveform ('Sine', 'Square', 'Triangle', 'Sawtooth', 'Noise'), frequency and endFrequency (Hz),
//                attack, hold, release (s), noise (0..1), gain (0..1), seed (uint),
//                pulse (loudness pulses per second, 0 = none) and pulseDepth (0..1)

globalThis.LAB_SOUNDS = [
  {
    csharp: 'MenuSounds.Click',
    label: 'Menu: click (item confirmed)',
    description: 'A bright, very short click with a slightly falling pitch.',
    params: { waveform: 'Triangle', frequency: 1800, endFrequency: 1700, attack: 0.001, hold: 0.004, release: 0.03, noise: 0.05, gain: 0.1, seed: 1, pulse: 0, pulseDepth: 0 },
  },
];
