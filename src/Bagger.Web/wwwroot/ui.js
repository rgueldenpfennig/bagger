// Generic screen renderer imported by C# (Bagger.Web.Interop.UiInterop). Display only: it draws the
// top screen's view model (computed in Bagger.Core.Ui) as an HTML overlay and reports clicks/taps back.
// Focus, navigation and every decision live in C#; new screens need no changes here.

let overlay = null;
let frameRateReadout = null;
let focusReturnTarget = null;
let activateHandler = null;
let model = null;

/**
 * Binds the renderer to its overlay element; `returnFocusTo` gets the focus when the last screen closes.
 * `frameRateElement` shows the debug frame-rate readout.
 */
export function attach(overlayElement, returnFocusTo, frameRateElement) {
  overlay = overlayElement;
  frameRateReadout = frameRateElement;
  focusReturnTarget = returnFocusTo;
  overlay.addEventListener('click', onClick);
}

/** `handler(screenId, itemId, option)` receives clicks and taps; `option` is -1 for buttons. */
export function setActivateHandler(handler) {
  activateHandler = handler;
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

/** Shows the screen described by `json` (Bagger.Core.Ui.ScreenJson), or closes the overlay for `null`. */
export function render(json) {
  const wasOpen = model !== null;
  model = JSON.parse(json);
  if (model === null) {
    overlay.hidden = true;
    overlay.replaceChildren();
    if (wasOpen) {
      focusReturnTarget.focus({ preventScroll: true });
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
    const { node, focusNode } = item.kind === 'OptionGroup' ? optionGroup(item, focused) : button(item, focused);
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

function optionGroup(item, focused) {
  const labelId = `item-label-${model.id}-${item.id}`;
  const node = element('div', {
    class: 'screen-options',
    role: 'radiogroup',
    'aria-labelledby': labelId,
    'aria-disabled': String(!item.enabled),
    'data-testid': `item-${model.id}-${item.id}`,
    'data-focused': String(focused),
  });
  const label = element('span', { id: labelId, class: 'screen-options-label' });
  label.textContent = item.label;
  node.append(label);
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
    node.append(option);
    if (selected) {
      focusNode = option;
    }
  });
  return { node, focusNode };
}

function onClick(event) {
  const target = event.target.closest('button[data-item]');
  if (!target || !model || !activateHandler) {
    return;
  }
  const option = target.dataset.option === undefined ? -1 : Number(target.dataset.option);
  activateHandler(model.id, target.dataset.item, option);
}

function element(tag, attributes) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes)) {
    node.setAttribute(name, value);
  }
  return node;
}
