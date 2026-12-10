// Generic screen renderer imported by C# (Bagger.Web.Interop.UiInterop). Display only: it draws the
// top screen's view model (computed in Bagger.Core.Ui) as an HTML overlay and reports clicks/taps and the
// mouse moving onto items back.
// Focus, navigation and every decision live in C#; new screens need no changes here.

let overlay = null;
let canvasElement = null;
let statusLine = null;
let frameRateReadout = null;
let garageButton = null;
let activateHandler = null;
let hoverHandler = null;
let lastPointer = null;
let garageHandler = null;
let model = null;

/**
 * Binds the renderer to its elements: the screen overlay, the game canvas (gets the focus when the last
 * screen closes), the status line, the debug frame-rate readout and the corner garage button.
 */
export function attach({ overlay: overlayElement, canvas, status, frameRate, garage }) {
  overlay = overlayElement;
  canvasElement = canvas;
  statusLine = status;
  frameRateReadout = frameRate;
  garageButton = garage;
  overlay.addEventListener('click', onClick);
  overlay.addEventListener('pointermove', onPointerMove);
  garageButton.addEventListener('click', () => garageHandler?.());
}

/** `handler(screenId, itemId, option)` receives clicks and taps; `option` is -1 for buttons. */
export function setActivateHandler(handler) {
  activateHandler = handler;
}

/** `handler(screenId, itemId)` receives the item the mouse moved onto, unless it already has the focus. */
export function setHoverHandler(handler) {
  hoverHandler = handler;
}

/** `handler()` receives clicks and taps on the corner garage button. */
export function setGarageHandler(handler) {
  garageHandler = handler;
}

/** True while a screen is shown. */
export function isOpen() {
  return model !== null;
}

/** Shows `text` (e.g. "60 FPS") in the frame-rate readout; an empty string hides it. */
export function setFrameRate(text) {
  frameRateReadout.textContent = text;
  frameRateReadout.hidden = text === '';
}

/** Shows `text` in the status line; an empty string hides it. */
export function setStatus(text) {
  statusLine.textContent = text;
}

/**
 * Sets the document language (`lang`), the canvas's accessible name and the garage button's text (all
 * translated by C#) and whether that button is shown.
 */
export function setPage(language, canvasLabel, garageLabel, showGarageButton) {
  document.documentElement.lang = language;
  canvasElement.setAttribute('aria-label', canvasLabel);
  garageButton.textContent = garageLabel;
  garageButton.hidden = !showGarageButton;
}

/** Shows the screen described by `json` (Bagger.Core.Ui.ScreenJson), or closes the overlay for `null`. */
export function render(json) {
  const wasOpen = model !== null;
  model = JSON.parse(json);
  if (model === null) {
    overlay.hidden = true;
    overlay.replaceChildren();
    if (wasOpen) {
      canvasElement.focus({ preventScroll: true });
    }
    return;
  }

  const titleId = `screen-title-${model.id}`;
  const dialog = element('section', {
    class: 'screen',
    role: 'dialog',
    'aria-modal': String(model.modal),
    'aria-labelledby': titleId,
    tabindex: '-1',
    'data-testid': `screen-${model.id}`,
  });
  const title = element('h1', { id: titleId });
  title.textContent = model.title;
  const items = element('div', { class: 'screen-items' });
  let focusTarget = dialog;
  for (const item of model.items) {
    const focused = item.id === model.focusedItem;
    const { node, focusNode } = item.kind === 'OptionGroup' ? optionGroup(item, focused)
      : item.kind === 'Slider' ? slider(item, focused)
      : item.kind === 'Text' ? text(item)
      : item.kind === 'Note' ? note(item) : button(item, focused);
    items.append(node);
    if (focused) {
      focusTarget = focusNode;
    }
  }
  dialog.append(title, items);
  overlay.replaceChildren(dialog);
  overlay.hidden = false;
  focusTarget.focus({ preventScroll: true });
}

function button(item, focused) {
  const node = element('button', {
    type: 'button',
    class: 'screen-button',
    'data-testid': `item-${model.id}-${item.id}`,
    'data-item': item.id,
    'data-focused': String(focused),
  });
  node.textContent = item.label;
  node.disabled = !item.enabled;
  return { node, focusNode: node };
}

// Read-only text (e.g. an error); announced by screen readers when it appears. Never focused.
function text(item) {
  const node = element('p', {
    class: 'screen-text',
    role: 'alert',
    'data-testid': `item-${model.id}-${item.id}`,
  });
  node.textContent = item.label;
  return { node, focusNode: null };
}

// Unobtrusive read-only text (e.g. the version). Never focused, not announced.
function note(item) {
  const node = element('p', {
    class: 'screen-note',
    'data-testid': `item-${model.id}-${item.id}`,
  });
  node.textContent = item.label;
  return { node, focusNode: null };
}

function optionGroup(item, focused) {
  const labelId = `item-label-${model.id}-${item.id}`;
  const node = element('div', {
    class: 'screen-options',
    role: 'radiogroup',
    'aria-labelledby': labelId,
    'aria-disabled': String(!item.enabled),
    'data-testid': `item-${model.id}-${item.id}`,
    'data-item': item.id,
    'data-focused': String(focused),
  });
  const label = element('span', { id: labelId, class: 'screen-options-label' });
  label.textContent = item.label;
  // The options wrap as one block, so on short screens they can sit next to the label or below it, never split.
  const choices = element('div', { class: 'screen-choices' });
  node.append(label, choices);
  let focusNode = node;
  item.options.forEach((text, index) => {
    const selected = index === item.selected;
    const option = element('button', {
      type: 'button',
      class: 'screen-button',
      role: 'radio',
      'aria-checked': String(selected),
      'data-testid': `item-${model.id}-${item.id}-${index}`,
      'data-item': item.id,
      'data-option': String(index),
    });
    option.textContent = text;
    option.disabled = !item.enabled;
    choices.append(option);
    if (selected) {
      focusNode = option;
    }
  });
  return { node, focusNode };
}

// A value on a scale of steps: only the selected step is shown, between − and + buttons that pick its neighbors
// (pointer only; the keyboard and gamepad step with Left/Right, handled in C#). The value carries the slider role.
function slider(item, focused) {
  const labelId = `item-label-${model.id}-${item.id}`;
  const testId = `item-${model.id}-${item.id}`;
  const node = element('div', {
    class: 'screen-slider',
    'data-testid': testId,
    'data-item': item.id,
    'data-focused': String(focused),
  });
  const label = element('span', { id: labelId, class: 'screen-options-label' });
  label.textContent = item.label;
  const last = item.options.length - 1;
  const value = element('div', {
    class: 'screen-slider-value',
    role: 'slider',
    tabindex: '-1',
    'aria-labelledby': labelId,
    'aria-valuemin': '0',
    'aria-valuemax': String(last),
    'aria-valuenow': String(item.selected),
    'aria-valuetext': item.options[item.selected],
    'aria-disabled': String(!item.enabled),
    'data-testid': `${testId}-value`,
  });
  value.textContent = item.options[item.selected];
  const choices = element('div', { class: 'screen-choices' });
  choices.append(
    sliderStep(item, testId, 'decrease', '\u2212', item.selected - 1),
    value,
    sliderStep(item, testId, 'increase', '+', item.selected + 1));
  node.append(label, choices);
  return { node, focusNode: value };
}

function sliderStep(item, testId, name, symbol, option) {
  const step = element('button', {
    type: 'button',
    class: 'screen-button screen-slider-step',
    tabindex: '-1',
    'aria-hidden': 'true',
    'data-testid': `${testId}-${name}`,
    'data-item': item.id,
    'data-option': String(option),
  });
  step.textContent = symbol;
  step.disabled = !item.enabled || option < 0 || option >= item.options.length;
  return step;
}

function onClick(event) {
  const target = event.target.closest('button[data-item]');
  if (!target || !model || !activateHandler) {
    return;
  }
  const option = target.dataset.option === undefined ? -1 : Number(target.dataset.option);
  activateHandler(model.id, target.dataset.item, option);
}

// Only real mouse (or pen) movement counts: re-rendering under a resting pointer can fire pointer events too,
// which would pull the focus back from the keyboard. Touch has no hover.
function onPointerMove(event) {
  if (event.pointerType === 'touch' || (lastPointer && lastPointer.x === event.clientX && lastPointer.y === event.clientY)) {
    return;
  }
  lastPointer = { x: event.clientX, y: event.clientY };
  const target = event.target.closest('[data-item]');
  if (target && model && hoverHandler && target.dataset.item !== model.focusedItem) {
    hoverHandler(model.id, target.dataset.item);
  }
}

function element(tag, attributes) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes)) {
    node.setAttribute(name, value);
  }
  return node;
}
