// The sounds the lab offers, with the values that are in the C# code today. To tune a new sound, add an entry
// here and to the map in tests/Bagger.E2E/SoundLabTests.cs (which checks that these values match the C# ones).
//
//   csharp:      the C# property holding the SynthParameters ("Class.Property"); the lab writes C# for it
//   label:       heading in the lab
//   description: the property's XML doc summary (also written into the generated C#)
//   params:      SynthParameters, times in seconds:
//                waveform ('Sine', 'Square', 'Triangle', 'Sawtooth', 'Noise'), frequency and endFrequency (Hz),
//                attack, hold, release (s), noise (0..1), gain (0..1), seed (uint),
//                pulse (loudness pulses per second, 0 = none) and pulseDepth (0..1),
//                lowPass (cutoff of the low-pass filter in Hz, 0 = none)

globalThis.LAB_SOUNDS = [
  {
    csharp: 'MenuSounds.Click',
    label: 'Menu: click (item confirmed)',
    description: 'A bright, very short click with a slightly falling pitch.',
    params: { waveform: 'Triangle', frequency: 1800, endFrequency: 1700, attack: 0.001, hold: 0.004, release: 0.03, noise: 0.05, gain: 0.1, seed: 1, pulse: 0, pulseDepth: 0, lowPass: 0 },
  },
  {
    csharp: 'MachineSounds.Engine',
    label: 'Machine: engine (loop)',
    description: "A diesel's deep, muffled hum with a soft beat (loop).",
    params: { waveform: 'Triangle', frequency: 36, endFrequency: 36, attack: 0, hold: 1, release: 0, noise: 0.45, gain: 1, seed: 2, pulse: 18, pulseDepth: 0.3, lowPass: 180 },
  },
  {
    csharp: 'MachineSounds.Hydraulics',
    label: 'Machine: hydraulics whine (loop)',
    description: "The hydraulic pumps' whine (loop).",
    params: { waveform: 'Triangle', frequency: 420, endFrequency: 420, attack: 0, hold: 1, release: 0, noise: 0.2, gain: 0.3, seed: 3, pulse: 0, pulseDepth: 0, lowPass: 0 },
  },
  {
    csharp: 'MachineSounds.Relief',
    label: 'Machine: over relief (loop)',
    description: "A strained, buzzing tone: oil forced over the relief valve (loop).",
    params: { waveform: 'Sawtooth', frequency: 610, endFrequency: 610, attack: 0, hold: 1, release: 0, noise: 0.35, gain: 0.25, seed: 4, pulse: 30, pulseDepth: 0.3, lowPass: 0 },
  },
  {
    csharp: 'MachineSounds.Tracks',
    label: 'Machine: track clatter (loop)',
    description: "The rhythmic clatter of track shoes (loop).",
    params: { waveform: 'Square', frequency: 90, endFrequency: 90, attack: 0, hold: 1, release: 0, noise: 0.7, gain: 0.5, seed: 5, pulse: 6, pulseDepth: 0.9, lowPass: 0 },
  },
  {
    csharp: 'MachineSounds.Tyres',
    label: 'Machine: tyres rolling (loop)',
    description: "Tyres rolling over the ground: a low hum with noise (loop).",
    params: { waveform: 'Sine', frequency: 70, endFrequency: 70, attack: 0, hold: 1, release: 0, noise: 0.5, gain: 0.4, seed: 6, pulse: 3, pulseDepth: 0.25, lowPass: 0 },
  },
  {
    csharp: 'MachineSounds.ToolClunk',
    label: 'Machine: tool change clunk',
    description: "The dull metal clunk of the quick coupler locking a new tool.",
    params: { waveform: 'Square', frequency: 160, endFrequency: 80, attack: 0.002, hold: 0.02, release: 0.15, noise: 0.4, gain: 0.45, seed: 7, pulse: 0, pulseDepth: 0, lowPass: 0 },
  },
];
