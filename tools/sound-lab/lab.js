// The sound lab's page: sliders for every sound in sounds.js, playback through Web Audio, a waveform preview and
// the C# to paste back into the game. The synthesis itself is synth.js (a port of SoundSynth).

(() => {
  const { SAMPLE_RATE, WAVEFORMS, render } = globalThis.SoundSynth;
  const STORAGE_KEY = 'bagger.soundLab';

  // key, slider min, max, step, unit, factor from the stored value (s, Hz, 0..1) to the slider value
  const CONTROLS = [
    ['frequency', 20, 8000, 1, 'Hz', 1],
    ['endFrequency', 20, 8000, 1, 'Hz', 1],
    ['attack', 0, 50, 0.1, 'ms', 1000],
    ['hold', 0, 1000, 0.5, 'ms', 1000],
    ['release', 0, 1000, 0.5, 'ms', 1000],
    ['noise', 0, 1, 0.01, '', 1],
    ['gain', 0, 1, 0.01, '', 1],
    ['seed', 0, 100, 1, '', 1],
    ['pulse', 0, 40, 0.5, 'Hz', 1],
    ['pulseDepth', 0, 1, 0.01, '', 1],
    ['lowPass', 0, 4000, 5, 'Hz', 1],
  ];

  const defaults = Object.fromEntries(globalThis.LAB_SOUNDS.map((sound) => [sound.csharp, sound.params]));
  let values = load();
  let context = null;
  let master = null;

  function load() {
    let saved = {};
    try {
      saved = JSON.parse(localStorage.getItem(STORAGE_KEY)) ?? {};
    } catch {
      // Unreadable: start from the C# values.
    }
    // Sounds added to sounds.js since the last visit start from their C# values.
    return Object.fromEntries(Object.entries(defaults).map(([id, params]) => [id, { ...params, ...saved[id] }]));
  }

  function save() {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(values));
  }

  function play(id) {
    if (!context) {
      context = new AudioContext();
      master = context.createGain();
      master.connect(context.destination);
    }
    master.gain.value = Number(document.getElementById('master').value);
    const samples = render(values[id]);
    const buffer = context.createBuffer(1, samples.length, SAMPLE_RATE);
    buffer.copyToChannel(samples, 0);
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.connect(master);
    context.resume();
    source.start();
  }

  // Min/max per pixel column, so short clicks and long sounds both read well.
  function draw(id, canvas, length) {
    const scale = devicePixelRatio;
    canvas.width = Math.max(1, canvas.clientWidth * scale);
    canvas.height = Math.max(1, canvas.clientHeight * scale);
    const g = canvas.getContext('2d');
    const samples = render(values[id]);
    g.clearRect(0, 0, canvas.width, canvas.height);
    g.strokeStyle = getComputedStyle(document.body).color;
    g.lineWidth = scale;
    g.beginPath();
    const mid = canvas.height / 2;
    for (let x = 0; x < canvas.width; x++) {
      const from = Math.floor((x / canvas.width) * samples.length);
      const to = Math.max(from + 1, Math.floor(((x + 1) / canvas.width) * samples.length));
      let min = 1;
      let max = -1;
      for (let i = from; i < to && i < samples.length; i++) {
        min = Math.min(min, samples[i]);
        max = Math.max(max, samples[i]);
      }
      g.moveTo(x + 0.5, mid - (max * mid));
      g.lineTo(x + 0.5, mid - (min * mid));
    }
    g.stroke();
    length.textContent = `${(samples.length / SAMPLE_RATE * 1000).toFixed(1)} ms`;
  }

  function show(value, unit, factor) {
    const shown = +(value * factor).toFixed(2);
    return unit ? `${shown} ${unit}` : String(shown);
  }

  function field(labelText, control) {
    const label = document.createElement('label');
    label.className = 'field';
    label.append(labelText, ...control);
    return label;
  }

  function build() {
    const root = document.getElementById('sounds');
    root.replaceChildren();
    globalThis.LAB_SOUNDS.forEach((sound, index) => {
      const id = sound.csharp;
      const set = document.createElement('fieldset');
      set.dataset.sound = id;
      const legend = document.createElement('legend');
      legend.textContent = sound.label;
      set.append(legend);

      const canvas = document.createElement('canvas');
      const length = document.createElement('span');
      length.className = 'length';
      const refresh = () => {
        draw(id, canvas, length);
        writeCSharp();
        save();
      };

      const waveform = document.createElement('select');
      for (const name of WAVEFORMS) {
        waveform.append(new Option(name, name, false, name === values[id].waveform));
      }
      waveform.addEventListener('change', () => {
        values[id].waveform = waveform.value;
        refresh();
        play(id);
      });
      set.append(field('waveform', [waveform]));

      for (const [key, min, max, step, unit, factor] of CONTROLS) {
        const input = Object.assign(document.createElement('input'), { type: 'range', min, max, step });
        input.value = values[id][key] * factor;
        const output = document.createElement('output');
        output.textContent = show(values[id][key], unit, factor);
        input.addEventListener('input', () => {
          values[id][key] = Number(input.value) / factor;
          output.textContent = show(values[id][key], unit, factor);
          refresh();
        });
        input.addEventListener('change', () => play(id));
        set.append(field(key, [input, output]));
      }

      const actions = document.createElement('div');
      actions.className = 'actions';
      const playButton = Object.assign(document.createElement('button'), { type: 'button', className: 'play' });
      playButton.textContent = index < 9 ? `Play (${index + 1})` : 'Play';
      playButton.addEventListener('click', () => play(id));
      const resetButton = Object.assign(document.createElement('button'), { type: 'button' });
      resetButton.textContent = 'Reset';
      resetButton.addEventListener('click', () => {
        values[id] = { ...defaults[id] };
        save();
        build();
      });
      actions.append(playButton, resetButton, length);
      set.append(canvas, actions);
      root.append(set);
      draw(id, canvas, length);
    });
    writeCSharp();
  }

  // C# literals as the codebase writes them: 2_200, 0.03f.
  const csInt = (value) => Math.round(value).toLocaleString('en-US').replaceAll(',', '_');
  const csFloat = (value) => `${+value.toFixed(4)}f`;

  // Only pulsed or filtered sounds name the pulse or the cutoff, as the C# code does (they default to 0).
  const pulse = (p) => (p.pulseDepth > 0 ? `, Pulse: ${csFloat(p.pulse)}, PulseDepth: ${csFloat(p.pulseDepth)}` : '')
    + (p.lowPass > 0 ? `, LowPass: ${csFloat(p.lowPass)}` : '');

  function writeCSharp() {
    const byClass = new Map();
    for (const sound of globalThis.LAB_SOUNDS) {
      const [cls, property] = sound.csharp.split('.');
      const p = values[sound.csharp];
      const line = `    /// <summary>${sound.description}</summary>\n`
        + `    public static SynthParameters ${property} { get; } = new(Waveform.${p.waveform}, ${csInt(p.frequency)}, ${csInt(p.endFrequency)}, `
        + `new Envelope(${csFloat(p.attack)}, ${csFloat(p.hold)}, ${csFloat(p.release)}), Noise: ${csFloat(p.noise)}, Gain: ${csFloat(p.gain)}, Seed: ${Math.round(p.seed)}${pulse(p)});`;
      byClass.set(cls, [...(byClass.get(cls) ?? []), line]);
    }
    document.getElementById('csharp').textContent = [...byClass]
      .map(([cls, lines]) => `    // ${cls}.cs\n${lines.join('\n\n')}`)
      .join('\n\n');
  }

  document.getElementById('reset-all').addEventListener('click', () => {
    values = Object.fromEntries(Object.entries(defaults).map(([id, params]) => [id, { ...params }]));
    localStorage.removeItem(STORAGE_KEY);
    build();
  });
  document.getElementById('copy').addEventListener('click', () => navigator.clipboard.writeText(document.getElementById('csharp').textContent));
  const masterInput = document.getElementById('master');
  masterInput.addEventListener('input', () => {
    document.getElementById('master-out').textContent = masterInput.value;
  });
  window.addEventListener('keydown', (event) => {
    const sound = globalThis.LAB_SOUNDS[Number(event.key) - 1];
    if (sound && event.target.tagName !== 'INPUT' && event.target.tagName !== 'SELECT') {
      play(sound.csharp);
    }
  });
  build();
})();
