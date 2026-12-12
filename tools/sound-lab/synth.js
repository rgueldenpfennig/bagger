// A line-by-line port of Bagger.Core.Audio.SoundSynth (and Envelope), so the sound lab plays exactly what the
// game would. Keep it in step with the C# code: tests/Bagger.E2E/SoundLabTests.cs compares the samples of every
// sound in sounds.js with SoundSynth.Render and fails when they differ.
//
// A classic script (not an ES module) on purpose: browsers refuse module imports from file:// pages, and the lab
// is opened straight from disk.

(() => {
  const SAMPLE_RATE = 48000; // SoundClip.DefaultSampleRate
  const WAVEFORMS = ['Sine', 'Square', 'Triangle', 'Sawtooth', 'Noise'];

  // C# does this math in 32-bit floats (the parameters are floats); rounding each step with fround gives the same
  // samples, and above all the same length, as SoundSynth.
  const f = Math.fround;

  // Envelope.LevelAt: linear attack, hold, quadratic release; times in seconds.
  function levelAt(e, time) {
    if (time < 0 || time >= e.duration) {
      return 0;
    }
    if (time < e.attack) {
      return f(time / e.attack);
    }
    if (time < f(e.attack + e.hold)) {
      return 1;
    }
    const remaining = f(1 - f(f(f(time - e.attack) - e.hold) / e.release));
    return f(remaining * remaining);
  }

  // SoundSynth.PulseLevel: 1 on every beat, 1 - depth halfway between two; computed in doubles like C#.
  function pulseLevel(pulse, depth, time) {
    if (depth === 0) {
      return 1;
    }
    const wave = 0.5 + (0.5 * Math.cos(2 * Math.PI * pulse * time));
    let peak = wave * wave;
    peak *= peak;
    return f(1 - depth + (depth * peak));
  }

  function oscillator(waveform, phase) {
    switch (waveform) {
      case 'Sine': return f(Math.sin(2 * Math.PI * phase));
      case 'Square': return phase < 0.5 ? 1 : -1;
      case 'Triangle': return f(1 - (4 * Math.abs(phase - 0.5)));
      case 'Sawtooth': return f((2 * phase) - 1);
      default: return 0;
    }
  }

  /** SoundSynth.Render: mono samples in [-1, 1] for the parameters `p` (see sounds.js for the fields). */
  function render(p, sampleRate = SAMPLE_RATE) {
    const frequency = f(p.frequency);
    const gain = f(p.gain);
    const envelope = { attack: f(p.attack), hold: f(p.hold), release: f(p.release) };
    envelope.duration = f(f(envelope.attack + envelope.hold) + envelope.release);
    const duration = envelope.duration;
    const samples = new Float32Array(Math.max(1, Math.ceil(f(duration * sampleRate))));
    const glide = Math.log(f(f(p.endFrequency) / frequency));
    const noise = p.waveform === 'Noise' ? 1 : f(p.noise);
    const pulse = f(p.pulse ?? 0);
    const pulseDepth = f(p.pulseDepth ?? 0);
    let random = p.seed >>> 0;
    let phase = 0;
    for (let i = 0; i < samples.length; i++) {
      const time = f(i / sampleRate);
      const tone = oscillator(p.waveform, phase);
      random = (Math.imul(random, 1664525) + 1013904223) >>> 0; // the same 32-bit LCG as C#
      const white = f(f((random >>> 8) / 8388608) - 1);
      samples[i] = f(f(f(1 - noise) * tone) + f(noise * white));
      phase += frequency * Math.exp(glide * time / duration) / sampleRate;
      phase -= Math.floor(phase);
    }
    const lowPassCutoff = f(p.lowPass ?? 0);
    if (lowPassCutoff > 0) {
      lowPass(samples, lowPassCutoff, sampleRate);
    }
    for (let i = 0; i < samples.length; i++) {
      const time = f(i / sampleRate);
      const level = f(levelAt(envelope, time) * pulseLevel(pulse, pulseDepth, time));
      const value = f(f(samples[i] * level) * gain);
      samples[i] = Math.min(1, Math.max(-1, value));
    }
    return samples;
  }

  // SoundSynth.LowPass: two one-pole stages in floats; the first pass finds the state at the clip's end, the second
  // starts from it, so a loop has no step at its seam.
  function lowPass(samples, cutoff, sampleRate) {
    const a = f(1 - Math.exp(-2 * Math.PI * cutoff / sampleRate));
    let first = 0;
    let second = 0;
    for (const sample of samples) {
      first = f(first + f(a * f(sample - first)));
      second = f(second + f(a * f(first - second)));
    }
    for (let i = 0; i < samples.length; i++) {
      first = f(first + f(a * f(samples[i] - first)));
      second = f(second + f(a * f(first - second)));
      samples[i] = second;
    }
  }

  globalThis.SoundSynth = Object.freeze({ SAMPLE_RATE, WAVEFORMS, render });
})();
