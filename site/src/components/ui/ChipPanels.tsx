import { createUniqueId, For, type JSX } from 'solid-js';

export interface ChipPanel<Id extends string> {
  id: Id;
  label: string;
}

export interface ChipPanelsProps<Id extends string, Panel extends ChipPanel<Id>> {
  label: string;
  panels: Panel[];
  selected: Id;
  onSelect: (id: Id) => void;
  children: (panel: Panel) => JSX.Element;
}

// Every panel is in the HTML and the checked radio decides in CSS which one shows, so the choice works without
// JavaScript. Each panel directly follows its chip for the `+` selector; `order` then puts the chips in one row.
export function ChipPanels<Id extends string, Panel extends ChipPanel<Id>>(
  props: ChipPanelsProps<Id, Panel>,
) {
  const name = createUniqueId();

  return (
    <fieldset class="flex min-w-0 flex-wrap gap-x-1.5 gap-y-4">
      <legend class="sr-only">{props.label}</legend>
      <For each={props.panels}>
        {(panel) => {
          return (
            <>
              <label class="relative inline-flex h-[30px] cursor-pointer items-center rounded-full border border-line-strong px-3 text-xs outline-offset-2 outline-accent hover:bg-selected has-checked:border-accent has-checked:bg-accent-ground has-checked:text-accent-soft has-focus-visible:outline-2">
                <input
                  class="sr-only"
                  type="radio"
                  name={name}
                  value={panel.id}
                  checked={panel.id === props.selected}
                  onChange={() => props.onSelect(panel.id)}
                />
                {panel.label}
              </label>
              <div class="order-1 hidden w-full min-w-0 [:has(:checked)+&]:block">
                {props.children(panel)}
              </div>
            </>
          );
        }}
      </For>
    </fieldset>
  );
}
