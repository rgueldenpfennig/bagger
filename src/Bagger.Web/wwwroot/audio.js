// Web Audio primitives imported by C# (Bagger.Web.Interop.AudioInterop). Keep it low-level: what plays and
// when is decided in C# (Bagger.Core.Audio); this module only creates buffers and nodes and applies parameters.
//
// Browsers only start audio from inside a user gesture, so the AudioContext is created (and resumed) in the
// first click, tap or key press; before that the state is 'locked' and nothing is attempted. While the tab is
// hidden the context is suspended. State changes are reported to C# through the handler set with
// setStateHandler. Float data arrives as raw IEEE-754 bits in Int32 MemoryViews (interop cannot marshal
// Span<float>), as in webgl.js.

const FLOATS_PER_VOICE = 3; // clip id, gain, pitch
// The level is measured over the last 8192 samples (~0.18 s). Browsers render audio in bursts (headless Chromium
// in ~60 ms ones), so a shorter window would miss a short click between two frames.
const LEVEL_SAMPLES = 8192;
const GESTURES = ['pointerdown', 'pointerup', 'click', 'touchend', 'keydown', 'keyup'];
// Loops glide to each frame's gain and rate with this time constant (s), so the 60 Hz steps are not heard as zipper
// noise; a loop that is no longer listed fades with the shorter one and stops after STOP_DELAY (s).
const LOOP_SMOOTHING = 0.03;
const LOOP_FADE = 0.015;
const STOP_DELAY = 0.1;

let state = 'unavailable';
let stateHandler = null;
let context = null;
let master = null;
let effects = null;
let analyser = null;

/** clip id (assigned by C#) → AudioBuffer */
const clips = new Map();
/** clip id → { source, gain, frame } of every loop that is playing */
const loops = new Map();
let submitCount = 0;

let voiceBits = new Int32Array(16 * FLOATS_PER_VOICE);
let voiceFloats = new Float32Array(voiceBits.buffer);
let loopBits = new Int32Array(16 * FLOATS_PER_VOICE);
let loopFloats = new Float32Array(loopBits.buffer);
const levelSamples = new Float32Array(LEVEL_SAMPLES);

/** Prepares audio; it starts with the first user gesture. Returns false when the browser has no Web Audio. */
export function attach() {
  if (typeof globalThis.AudioContext !== 'function') {
    return false;
  }

  state = 'locked';
  for (const type of GESTURES) {
    window.addEventListener(type, unlock, { capture: true });
  }
  document.addEventListener('visibilitychange', onVisibilityChange);
  return true;
}

/** 'locked', 'running', 'suspended' or 'unavailable'. */
export function getState() {
  return state;
}

/** C# is told about every state change after this call. */
export function setStateHandler(handler) {
  stateHandler = handler;
}

/** Stores a mono clip (float bits) under `id`, replacing an earlier one. */
export function loadClip(id, sampleRate, sampleBits) {
  if (!context) {
    return;
  }
  const samples = new Float32Array(sampleBits.slice().buffer);
  const buffer = context.createBuffer(1, samples.length, sampleRate);
  buffer.copyToChannel(samples, 0);
  clips.set(id, buffer);
}

/**
 * The per-frame call: applies the master and effects gains, starts every one-shot (clip id, gain, pitch as float bits)
 * on the effects bus, keeps exactly the listed loops playing (same layout) and returns the RMS level of the master
 * output.
 */
export function submit(bits, loopBitsView, masterGain, effectsGain) {
  if (!context) {
    return 0;
  }
  // Set directly, not ramped: a voice started in this call must already play at the new level (the preview tick).
  if (master.gain.value !== masterGain) {
    master.gain.value = masterGain;
  }
  if (effects.gain.value !== effectsGain) {
    effects.gain.value = effectsGain;
  }
  if (bits.length > voiceBits.length) {
    voiceBits = new Int32Array(bits.length * 2);
    voiceFloats = new Float32Array(voiceBits.buffer);
  }
  bits.copyTo(voiceBits);

  for (let i = 0; i < bits.length; i += FLOATS_PER_VOICE) {
    const buffer = clips.get(voiceFloats[i]);
    if (!buffer) {
      continue;
    }
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.playbackRate.value = voiceFloats[i + 2];
    const gain = context.createGain();
    gain.gain.value = voiceFloats[i + 1];
    source.connect(gain).connect(effects);
    source.onended = () => gain.disconnect();
    source.start();
  }

  updateLoops(loopBitsView);

  analyser.getFloatTimeDomainData(levelSamples);
  let sum = 0;
  for (const sample of levelSamples) {
    sum += sample * sample;
  }
  return Math.sqrt(sum / levelSamples.length);
}

// Starts the listed loops that are not playing, glides the others to their new gain and rate, and fades out and stops
// every loop that is not listed (also when the game stopped asking for it in a menu).
function updateLoops(bits) {
  if (bits.length > loopBits.length) {
    loopBits = new Int32Array(bits.length * 2);
    loopFloats = new Float32Array(loopBits.buffer);
  }
  bits.copyTo(loopBits);
  const now = context.currentTime;
  const frame = ++submitCount;

  for (let i = 0; i < bits.length; i += FLOATS_PER_VOICE) {
    const id = loopFloats[i];
    let loop = loops.get(id);
    if (!loop) {
      const buffer = clips.get(id);
      if (!buffer) {
        continue;
      }
      const source = context.createBufferSource();
      source.buffer = buffer;
      source.loop = true;
      source.playbackRate.value = loopFloats[i + 2];
      const gain = context.createGain();
      gain.gain.value = 0; // fades in, so a loop never starts with a click
      source.connect(gain).connect(effects);
      source.onended = () => gain.disconnect();
      source.start();
      loop = { source, gain };
      loops.set(id, loop);
    }
    loop.frame = frame;
    loop.gain.gain.setTargetAtTime(loopFloats[i + 1], now, LOOP_SMOOTHING);
    loop.source.playbackRate.setTargetAtTime(loopFloats[i + 2], now, LOOP_SMOOTHING);
  }

  for (const [id, loop] of loops) {
    if (loop.frame !== frame) {
      loop.gain.gain.setTargetAtTime(0, now, LOOP_FADE);
      loop.source.stop(now + STOP_DELAY);
      loops.delete(id);
    }
  }
}

function setState(next) {
  if (next !== state) {
    state = next;
    stateHandler?.(state);
  }
}

// Runs inside a user gesture, so resume() is allowed. Keys like Escape are no user activation in every
// browser: then the context stays suspended and the next gesture tries again.
function unlock() {
  try {
    if (!context) {
      context = new AudioContext();
      // voices → effects bus → master → analyser → speakers
      master = context.createGain();
      effects = context.createGain();
      analyser = context.createAnalyser();
      analyser.fftSize = LEVEL_SAMPLES;
      effects.connect(master);
      master.connect(analyser).connect(context.destination);
      context.addEventListener('statechange', onContextStateChange);
    }
    // Without user activation the promise stays pending or rejects with NotAllowedError: still locked.
    context.resume().then(onContextStateChange, (error) => {
      if (error?.name !== 'NotAllowedError') {
        fail();
      }
    });
  } catch {
    fail();
  }
}

function onContextStateChange() {
  switch (context?.state) {
    case undefined:
      break;
    case 'running':
      for (const type of GESTURES) {
        window.removeEventListener(type, unlock, { capture: true });
      }
      setState('running');
      break;
    case 'closed':
      fail();
      break;
    default: // 'suspended' (and Safari's 'interrupted')
      setState(state === 'locked' ? 'locked' : 'suspended');
      break;
  }
}

function onVisibilityChange() {
  if (state !== 'running' && state !== 'suspended') {
    return;
  }
  const hidden = document.visibilityState === 'hidden';
  (hidden ? context.suspend() : context.resume()).catch(fail);
}

function fail() {
  for (const type of GESTURES) {
    window.removeEventListener(type, unlock, { capture: true });
  }
  document.removeEventListener('visibilitychange', onVisibilityChange);
  context?.close().catch(() => {});
  context = null;
  clips.clear();
  loops.clear();
  setState('unavailable');
}
