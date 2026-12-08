// HUD and key help panel, imported by C# (Bagger.Web.Interop.HudInterop). Display only: C# (Bagger.Core.Hud)
// decides what is shown and formats every value and text; this module only writes them into the page.
// Both layers are non-modal: they never take focus or catch clicks (see main.css), so the game keeps its keys.

let hud = null;
let helpPanel = null;
let fillItem = null;
const values = {};

/** Binds the module to the HUD (`<section>` with `[data-hud]` items) and the key help panel. */
export function attach({ hud: hudElement, help }) {
  hud = hudElement;
  helpPanel = help;
  for (const item of hud.querySelectorAll('[data-hud]')) {
    values[item.dataset.hud] = { label: item.querySelector('dt'), value: item.querySelector('dd') };
  }
  fillItem = hud.querySelector('[data-hud="fill"]');
}

/** Shows the HUD's values (all formatted by C#); an empty `fill` hides the fill. */
export function update(visible, keyHelpVisible, tool, fill, speed, camera) {
  hud.hidden = !visible;
  helpPanel.hidden = !keyHelpVisible;
  values.tool.value.textContent = tool;
  values.fill.value.textContent = fill;
  values.speed.value.textContent = speed;
  values.camera.value.textContent = camera;
  fillItem.hidden = fill === '';
}

/** Sets the HUD labels and rebuilds the key help panel from `json` (Bagger.Core.Hud.HudTexts). */
export function setTexts(json) {
  const texts = JSON.parse(json);
  hud.setAttribute('aria-label', texts.label);
  values.tool.label.textContent = texts.toolLabel;
  values.fill.label.textContent = texts.fillLabel;
  values.speed.label.textContent = texts.speedLabel;
  values.camera.label.textContent = texts.cameraLabel;

  const title = element('h2', { id: 'help-title', class: 'help-title' });
  title.textContent = texts.keyHelp.title;
  const groups = element('div', { class: 'help-groups' });
  for (const group of texts.keyHelp.groups) {
    const table = element('table', { class: 'help-group', 'data-testid': `help-group-${group.id}` });
    const caption = element('caption');
    caption.textContent = group.title;
    const body = element('tbody');
    for (const row of group.rows) {
      const tr = element('tr', { 'data-testid': `help-row-${row.id}` });
      const label = element('th', { scope: 'row' });
      label.textContent = row.label;
      const keys = element('td');
      row.keys.forEach((alternative, index) => {
        if (index > 0) {
          keys.append(', ');
        }
        alternative.forEach((key, position) => {
          if (position > 0) {
            keys.append(' / ');
          }
          const kbd = element('kbd');
          kbd.textContent = key;
          keys.append(kbd);
        });
      });
      tr.append(label, keys);
      body.append(tr);
    }
    table.append(caption, body);
    groups.append(table);
  }
  helpPanel.replaceChildren(title, groups);
}

function element(tag, attributes = {}) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes)) {
    node.setAttribute(name, value);
  }
  return node;
}
