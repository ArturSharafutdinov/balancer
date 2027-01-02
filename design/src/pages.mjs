// Pages made of repeated rows and controls. They are written as templates, so each control exists once.
const QUIET='height: 32px; padding: 0 14px; border: 0; border-radius: 6px; background: #262d31; white-space: nowrap';
// controls shared by Rules and Settings
const controls=`<sc-for list="{{ r.controls }}" as="c" hint-placeholder-count="1">
<sc-if value="{{ c.step }}" hint-placeholder-val="{{ true }}"><div role="group" aria-label="{{ c.label }}" style="display: flex; align-items: center; height: 32px; border-radius: 8px; background: #121618">
<button type="button" class="step" aria-label="Less" onClick="{{ c.less }}" disabled="{{ c.atMin }}" style="width: 32px; height: 32px; padding: 0; border: 0; border-radius: 8px; background: transparent; font-size: 16px">−</button>
<span aria-live="polite" style="width: {{ c.width }}; text-align: center; font-variant-numeric: tabular-nums; white-space: nowrap">{{ c.value }}</span>
<button type="button" class="step" aria-label="More" onClick="{{ c.more }}" disabled="{{ c.atMax }}" style="width: 32px; height: 32px; padding: 0; border: 0; border-radius: 8px; background: transparent; font-size: 16px">+</button></div></sc-if>
<sc-if value="{{ c.seg }}" hint-placeholder-val="{{ false }}"><div role="group" aria-label="{{ c.label }}" style="display: flex; padding: 3px; border-radius: 8px; background: #121618"><sc-for list="{{ c.seg }}" as="o" hint-placeholder-count="2"><button type="button" class="seg" aria-pressed="{{ o.on }}" onClick="{{ o.pick }}" style="height: 26px; padding: 0 12px; border: 0; border-radius: 6px; background: {{ o.bg }}; color: {{ o.color }}">{{ o.text }}</button></sc-for></div></sc-if>
<sc-if value="{{ c.toggle }}" hint-placeholder-val="{{ false }}"><button type="button" role="switch" aria-checked="{{ c.on }}" aria-label="{{ c.label }}" onClick="{{ c.toggle }}" style="position: relative; margin-right: {{ c.gap }}; width: 44px; height: 24px; padding: 0; border: 0; border-radius: 12px; background: {{ c.track }}"><span style="position: absolute; top: 4px; left: {{ c.knob }}; width: 16px; height: 16px; border-radius: 8px; background: {{ c.dot }}"></span></button></sc-if>
<sc-if value="{{ c.button }}" hint-placeholder-val="{{ false }}"><button type="button" class="quiet" style="${QUIET}">{{ c.button }}</button></sc-if>
<sc-if value="{{ c.menu }}" hint-placeholder-val="{{ false }}"><div style="position: relative"><button type="button" class="quiet" aria-haspopup="listbox" aria-expanded="{{ c.expanded }}" aria-label="{{ c.label }}" onClick="{{ c.menu }}" style="display: flex; align-items: center; justify-content: space-between; width: 144px; height: 32px; padding: 0 12px; border: 0; border-radius: 6px; background: #262d31"><span>{{ c.value }}</span><svg width="10" height="6" viewBox="0 0 10 6" aria-hidden="true"><path d="M1 1l4 4 4-4" stroke="#a3adb1" fill="none"></path></svg></button>
<sc-if value="{{ c.expanded }}" hint-placeholder-val="{{ false }}"><div role="listbox" aria-label="{{ c.label }}" style="position: absolute; z-index: 2; top: 36px; right: 0; width: 144px; box-sizing: border-box; padding: 4px; border: 1px solid #30383c; border-radius: 8px; background: #1a1f22; box-shadow: 0 8px 24px rgba(0,0,0,.45)"><sc-for list="{{ c.options }}" as="o" hint-placeholder-count="2"><button type="button" class="act" role="option" aria-selected="{{ o.on }}" onClick="{{ o.pick }}" style="display: block; width: 100%; height: 32px; padding: 0 8px; border: 0; border-radius: 4px; background: {{ o.bg }}; text-align: left">{{ o.text }}</button></sc-for></div></sc-if></div></sc-if>
<sc-if value="{{ c.href }}" hint-placeholder-val="{{ false }}"><a class="quiet open" href="{{ c.href }}" style="display: flex; align-items: center; box-sizing: border-box; ${QUIET}">{{ c.text }}</a></sc-if>
</sc-for>`;
const rows=(h)=>`<sc-for list="{{ rows }}" as="r" hint-placeholder-count="4">
<div style="flex: none; display: flex; align-items: center; justify-content: space-between; gap: 24px; height: ${h}px; box-sizing: border-box; border-top: 1px solid #293034">
<div style="min-width: 0"><div>{{ r.name }}</div><div style="font-size: 12px; line-height: 16px; color: #a3adb1">{{ r.note }}</div></div>
<div style="flex: none; display: flex; align-items: center; gap: 8px">
${controls}
</div>
</div>
</sc-for>`;
const bar=`<sc-if value="{{ bar }}" hint-placeholder-val="{{ false }}">
<div aria-live="polite" style="text-align: right"><div style="font-weight: 600">{{ bar.title }}</div><div style="color: #a3adb1">{{ bar.note }}</div></div>
<sc-if value="{{ bar.undo }}" hint-placeholder-val="{{ true }}"><button type="button" class="quiet" onClick="{{ bar.undo }}" style="margin-left: 20px; height: 36px; padding: 0 16px; border: 0; border-radius: 6px; background: #262d31">{{ bar.undoText }}</button></sc-if>
<sc-if value="{{ bar.save }}" hint-placeholder-val="{{ true }}"><button type="button" class="main" onClick="{{ bar.save }}" style="margin-left: 8px; height: 36px; padding: 0 20px; border: 0; border-radius: 6px; background: #e3b94f; color: #14181a; font-weight: 600">Save</button></sc-if>
</sc-if>`;
const H1='margin: 0; font-size: 20px; line-height: 28px; font-weight: 400';
export const rules = `<h1 style="${H1}">Rules</h1>
<p style="margin: 4px 0 16px; color: #a3adb1">Stricter rules start right away, looser ones after 24 hours</p>
${rows(54)}
<section aria-labelledby="apps" style="flex: 1; min-height: 0; margin-top: 20px; display: flex; flex-direction: column">
<div style="flex: none; display: flex; align-items: center; justify-content: space-between; height: 40px"><h2 id="apps" style="margin: 0; font-size: 14px; line-height: 20px; font-weight: 600">Blocked programs</h2><button type="button" class="quiet" onClick="{{ add }}" style="${QUIET}">Add program</button></div>
<div class="scroll" style="flex: 0 1 auto; min-height: 0; overflow-y: auto">
<sc-for list="{{ apps }}" as="a" hint-placeholder-count="3">
<div style="display: flex; align-items: center; gap: 16px; height: 40px; box-sizing: border-box; border-top: 1px solid #293034">
<span style="width: 220px; flex: none">{{ a.name }}</span>
<span style="flex: 1; min-width: 0; font-size: 12px; color: #a3adb1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">{{ a.path }}</span>
<sc-if value="{{ a.remove }}" hint-placeholder-val="{{ true }}"><button type="button" class="step" aria-label="{{ a.label }}" onClick="{{ a.remove }}" style="height: 28px; padding: 0 14px; border: 0; border-radius: 6px; background: transparent; color: #a3adb1">Remove</button></sc-if>
</div>
</sc-for>
</div>
</section>
<div style="flex: none; height: 72px; display: flex; align-items: center; justify-content: flex-end">
${bar}
</div>
`;
export const settings = `<h1 style="${H1}">Settings</h1>
<p style="margin: 4px 0 16px; color: #a3adb1">Changes that loosen rules start after 24 hours</p>
${rows(64)}
<div style="flex: 1; border-top: 1px solid #293034"></div>
<div style="flex: none; display: flex; align-items: center; height: 72px"><span style="flex: 1; font-size: 12px; line-height: 16px; color: #a3adb1">Version 0.1, open source, MIT license</span>
${bar}
</div>
`;
const box='width: 100%; box-sizing: border-box; height: 36px; padding: 0 12px; border: 1px solid #59656b; border-radius: 6px; background: #121618; color: #ecefef; font: inherit';
export const messages = `<div style="flex: none; height: 28px; display: flex; align-items: center; justify-content: space-between">
<h1 style="${H1}"><a class="crumb" href="Settings.dc.html" style="color: #a3adb1; text-decoration: none">Settings</a><span aria-hidden="true" style="margin: 0 10px; color: #a3adb1">›</span>Messages</h1>
<div style="display: flex; gap: 8px"><button type="button" class="quiet" aria-expanded="{{ importing }}" onClick="{{ startImport }}" style="${QUIET}">Import</button><button type="button" class="quiet" style="${QUIET}">Export</button><button type="button" class="quiet" onClick="{{ add }}" style="${QUIET}">Add message</button></div>
</div>
<div role="group" aria-label="When the message appears" style="flex: none; align-self: flex-start; display: flex; margin-top: 20px; padding: 3px; border-radius: 8px; background: #121618"><sc-for list="{{ sets }}" as="o" hint-placeholder-count="4"><button type="button" class="seg" aria-pressed="{{ o.on }}" onClick="{{ o.pick }}" style="height: 28px; padding: 0 14px; border: 0; border-radius: 6px; background: {{ o.bg }}; color: {{ o.color }}">{{ o.text }}</button></sc-for></div>
<div aria-live="polite" style="flex: none; display: flex; align-items: center; gap: 12px; height: 40px; font-size: 12px; line-height: 16px; color: {{ whenInk }}"><span>{{ when }}</span><sc-if value="{{ undo }}" hint-placeholder-val="{{ false }}"><button type="button" class="undo" onClick="{{ undo }}" style="padding: 4px 0; border: 0; background: transparent; color: #e3b94f; font-size: 12px">Undo</button></sc-if></div>
<sc-if value="{{ importing }}" hint-placeholder-val="{{ false }}"><section aria-label="Import messages" style="flex: none; display: flex; gap: 40px; padding: 16px 0 20px; border-top: 1px solid #293034">
<div style="flex: 1; min-width: 0">
<div style="font-weight: 600">Import from text file</div>
<p style="margin: 4px 0 0; color: #a3adb1">Two lines per message: reason, then activity. Empty line between messages.</p>
<p style="margin: 8px 0 16px; color: #a3adb1">New messages go to “{{ target }}”, existing ones stay</p>
<div style="display: flex; gap: 8px"><button type="button" class="main" onClick="{{ choose }}" style="height: 32px; padding: 0 18px; border: 0; border-radius: 6px; background: #e3b94f; color: #14181a; font-weight: 600">Choose file</button><button type="button" class="quiet" onClick="{{ cancelImport }}" style="${QUIET}">Cancel</button></div>
</div>
<div style="flex: none; width: 400px; box-sizing: border-box; padding: 12px 16px; border-radius: 8px; background: #121618; font-size: 12px; line-height: 18px"><div style="margin-bottom: 6px; color: #a3adb1">messages.txt</div><div>Evenings are short. Keep this one for your plans.</div><div>Cook something new.</div><div style="height: 12px"></div><div>Boredom isn't a reason to play.</div><div>Tidy one shelf.</div></div>
</section></sc-if>
<div class="scroll" style="flex: 1; min-height: 0; overflow-y: auto; padding-bottom: 16px">
<sc-for list="{{ list }}" as="m" hint-placeholder-count="5">
<div style="border-top: 1px solid #293034">
<sc-if value="{{ m.closed }}" hint-placeholder-val="{{ true }}"><div style="display: flex; align-items: center; gap: 16px; height: 60px">
<button type="button" class="msg" onClick="{{ m.open }}" style="flex: 1; min-width: 0; height: 60px; padding: 0; border: 0; background: transparent; text-align: left"><span style="display: block; color: {{ m.ink }}; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">{{ m.why }}</span><span style="display: block; font-size: 12px; line-height: 16px; color: #a3adb1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">{{ m.instead }}</span></button>
<button type="button" role="switch" aria-checked="{{ m.on }}" aria-label="Show message" onClick="{{ m.toggle }}" style="flex: none; position: relative; width: 44px; height: 24px; padding: 0; border: 0; border-radius: 12px; background: {{ m.track }}"><span style="position: absolute; top: 4px; left: {{ m.knob }}; width: 16px; height: 16px; border-radius: 8px; background: {{ m.dot }}"></span></button>
</div></sc-if>
<sc-if value="{{ m.editing }}" hint-placeholder-val="{{ false }}"><div style="padding: 16px 0 20px">
<label style="display: block; font-size: 12px; line-height: 16px; color: #a3adb1">Reason<input value="{{ m.why }}" onChange="{{ m.setWhy }}" style="display: block; margin: 4px 0 12px; ${box}; font-size: 14px"></label>
<label style="display: block; font-size: 12px; line-height: 16px; color: #a3adb1">Activity<input value="{{ m.instead }}" onChange="{{ m.setInstead }}" style="display: block; margin: 4px 0 14px; ${box}; font-size: 14px"></label>
<div style="display: flex; gap: 8px"><button type="button" class="main" onClick="{{ m.close }}" style="height: 32px; padding: 0 18px; border: 0; border-radius: 6px; background: #e3b94f; color: #14181a; font-weight: 600">Done</button><button type="button" class="quiet" onClick="{{ m.remove }}" style="${QUIET}">Delete</button></div>
</div></sc-if>
</div>
</sc-for>
</div>
`;
