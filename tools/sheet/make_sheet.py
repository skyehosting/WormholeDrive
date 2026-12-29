"""The recipe sheet to hand to players: one self-contained HTML, from the same recipes the blocks are built with.
    python make_sheet.py <output.html>        (tools/content/recipes.json, docs/research/recipes.json and icons/)"""
import base64, html, json, pathlib, sys
ROOT = pathlib.Path(__file__).resolve().parents[2]
COST = json.loads((ROOT / "tools/content/recipes.json").read_text(encoding="utf-8"))
GAME = {i["name"]: i for i in json.loads((ROOT / "docs/research/recipes.json").read_text(encoding="utf-8"))["components_and_ores"]}
ICONS = ROOT / "docs/research/icons"
used = {}

def icon(file, size=32, alt=""):
    name = pathlib.Path(file).stem
    used[name] = base64.b64encode((ICONS / f"{name}.png").read_bytes()).decode()
    return f'<i class="i {name}" style="width:{size}px;height:{size}px"></i>'

n = lambda v: f"{v:,.0f}"
e = html.escape
# The figures are those of a fresh config.json (Rules/WormholeConfig.cs). A server may have others.
opening = lambda km, ring, f=1: f * ((0.25 + 1.25 * (km / 1000) ** 1.2) * (ring / 60) ** 0.75 + (10 + 20 * km / 1000) * ring / 60 * 20 / 3600) # 20 s open
gate_open = lambda km, ring: 3 * (0.25 + 1.25 * (km / 1000) ** 1.2) * (ring / 60) ** 0.75
coolant = lambda km, ring, f=1, p=1: (150 + 500 * km / 1000 + (10 + 20 * km / 1000) * p * 0.1 * 20) * f * (ring / 60) ** 0.5  # x 25 L of hydrogen or 7 ice; 20 s open
DRIVES = [
    dict(key="Small", name="Small drive", block="Wormhole Jump Drive (small)", icon="block_gyroscope_2_5m", size="2.5 m", facts=[
        ("Reach", "500 km"), ("Time inside", "6 s for 500 km"), ("Ships", "up to 40 m wide"), ("Charge for 500 km, 25 m ring", f"{opening(500, 25, .6):.2f} MWh"), ("Charges with", "5 MW"),
        ("Cooling after that", f"{coolant(500, 25, 1.1, .6) * 25:,.0f} L hydrogen or {coolant(500, 25, 1.1, .6) * 7:,.0f} ice")]),
    dict(key="Large", name="Large drive", block="Wormhole Jump Drive", icon="block_wormhole_jump_drive_7_5m", size="7.5 m", facts=[
        ("Reach", "2,000 km"), ("Time inside", "10 s for each 1,000 km"), ("Ships", "up to 400 m wide"), ("Charge for 2,000 km, 100 m ring", f"{opening(2000, 100):.1f} MWh"), ("Charges with", "20 MW"),
        ("Cooling after that", f"{coolant(2000, 100) * 25:,.0f} L hydrogen or {coolant(2000, 100) * 7:,.0f} ice")]),
    dict(key="Station", name="Station drive", block="Wormhole Station Drive", icon="block_gravity_generator_5m", size="5 m", facts=[
        ("Reach", "4,000 km, station to station"), ("Time inside", "10 s for each 1,000 km"), ("Gate", "10 to 200 m wide"), ("Opens a 25 m gate over 4,000 km for", f"{gate_open(4000, 25):.1f} MWh"), ("And holds it with", "84 MW, shared by the two stations"), ("Needs", "a station drive at both ends"), ("Cooling", "ice or hydrogen, all the time, shared too (the server may have it off)")]),
]
parts, ores = [], []
for d in DRIVES:
    c = COST[d["key"]]
    d["all"] = {}
    for group in ("critical", "optional"):
        for name, amount in c[group].items():
            d["all"][name] = d["all"].get(name, 0) + amount
            if name not in parts: parts.append(name)
    d["mass"] = sum(GAME[k]["massKg"] * a for k, a in d["all"].items())
    d["time"] = sum(d["all"].values()) * c["tenths"] / 10
    d["ore"] = {}
    for k, a in d["all"].items():
        for ore, per in GAME[k]["rawOre"].items():
            d["ore"][ore] = d["ore"].get(ore, 0) + per * a
            if ore not in ores: ores.append(ore)
ores.sort(key=lambda o: -sum(d["ore"].get(o, 0) for d in DRIVES))

def lines(items):
    return "".join(f'<li>{icon(GAME[k]["icon"])}<span>{e(k)}{"<em>Fabricator</em>" if GAME[k].get("fabricatorOnly") else ""}</span><b>{n(a)}</b></li>' for k, a in items.items())

def drive(d):
    c = COST[d["key"]]
    facts = "".join(f"<div><dt>{e(a)}</dt><dd>{e(b)}</dd></div>" for a, b in d["facts"])
    return f'''<section class="drive"><header>{icon(d["icon"], 72)}<div><h2>{e(d["name"])}</h2><p>{e(d["block"])}, {d["size"]}</p></div></header>
<dl>{facts}</dl><h3>To make it work</h3><ul>{lines(c["critical"])}</ul><h3>To finish it</h3><ul>{lines(c["optional"])}</ul>
<p class="sum">{n(sum(d["all"].values()))} parts, {d["mass"] / 1000:.1f} t, {n(d["time"] // 60)} min {n(d["time"] % 60)} s to weld</p></section>'''

# Every part, and what it is made of, down to what comes out of a smelter or refinery.
chain, queue = [], list(parts)
while queue:
    k = queue.pop(0)
    if k in chain: continue
    chain.append(k)
    queue += [i["item"] for i in GAME[k]["recipe"]["inputs"] if GAME[i["item"]]["type"] != "Ore"]
ORDER = {"Fabricator": 0, "Assembler": 1, "Refinery": 2, "Smelter": 3}
chain.sort(key=lambda k: (ORDER.get(GAME[k]["madeIn"], 9), k))
made = "".join(f'''<tr><td>{icon(GAME[k]["icon"])}</td><th scope="row">{e(k)}</th><td>{e(GAME[k]["madeIn"])}</td><td class="from">{"".join(f'<span>{icon(GAME[i["item"]]["icon"], 24)}{n(i["amount"])} {e(i["item"])}</span>' for i in GAME[k]["recipe"]["inputs"])}</td></tr>''' for k in chain)
ore = "".join(f'<tr><td>{icon(GAME[o]["icon"])}</td><th scope="row">{e(o)}</th>{"".join(f"<td class=num>{n(d["ore"][o]) if o in d["ore"] else "–"}</td>" for d in DRIVES)}</tr>' for o in ores)
total = "".join(f'<td class="num">{n(sum(d["ore"].values()))}</td>' for d in DRIVES)
page = f'''<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Wormhole drives: what they cost to build</title>
<style>
:root{{--bg:#14181d;--panel:#1c2229;--line:#303943;--text:#e6ebf0;--soft:#9fadba;--mark:#6fb6ff;--s:clamp(14px,.35vw + 11px,17px)}}
*{{box-sizing:border-box}}body{{margin:0;background:var(--bg);color:var(--text);font:400 var(--s)/1.5 "Segoe UI",system-ui,sans-serif}}
main{{max-width:1480px;margin:0 auto;padding:clamp(16px,3vw,48px)}}
h1{{font-size:clamp(1.6rem,2.6vw,2.4rem);line-height:1.2;font-weight:600;margin:0 0 .4rem;text-wrap:balance}}h2{{font-size:1.35rem;font-weight:600;margin:0;line-height:1.25}}
h3{{font-size:1rem;font-weight:600;margin:1.4rem 0 .3rem}}.big{{margin:3rem 0 .8rem}}p{{margin:0;color:var(--soft);max-width:75ch}}
.drives{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,340px),1fr));gap:20px;margin-top:2rem;align-items:start}}
.drive{{background:var(--panel);border:1px solid var(--line);border-radius:6px;padding:20px}}
.drive header{{display:flex;gap:16px;align-items:center}}.i{{background:#2a333d center/86% no-repeat;border-radius:4px;flex:none;display:block;print-color-adjust:exact;-webkit-print-color-adjust:exact}}
dl{{margin:1rem 0 0;border-top:1px solid var(--line)}}dl div{{display:grid;grid-template-columns:1fr 1fr;gap:12px;padding:.45rem 0;border-bottom:1px solid var(--line)}}dt{{color:var(--soft)}}dd{{margin:0;text-align:right}}
ul{{list-style:none;margin:0;padding:0}}li{{display:grid;grid-template-columns:32px 1fr auto;gap:12px;align-items:center;min-height:44px;border-bottom:1px solid var(--line)}}li:last-child{{border-bottom:0}}
b,.num{{font-variant-numeric:tabular-nums;font-weight:600}}em{{font-style:normal;color:var(--mark);font-size:.85em;margin-left:.6em;white-space:nowrap}}.sum{{margin-top:1rem;padding-top:.8rem;border-top:1px solid var(--line)}}
.wrap{{overflow-x:auto;border:1px solid var(--line);border-radius:6px;background:var(--panel)}}table{{border-collapse:collapse;width:100%}}td,th{{padding:.4rem .9rem;text-align:left;border-bottom:1px solid var(--line);vertical-align:middle}}tr:last-child>*{{border-bottom:0}}
thead th{{color:var(--soft);font-weight:400}}tbody th{{font-weight:400;white-space:nowrap}}td:first-child{{width:50px;padding-right:0}}.num{{text-align:right}}thead .num{{font-weight:400}}
.from{{display:flex;flex-wrap:wrap;gap:.3rem 1.2rem}}.from span{{display:inline-flex;gap:.4rem;align-items:center;white-space:nowrap}}tfoot>tr>*{{border-top:1px solid var(--line);font-weight:600}}
@media(max-width:640px){{td,th{{padding:.4rem .5rem}}.made td:nth-child(3){{color:var(--soft)}}.made tr{{display:grid;grid-template-columns:44px 1fr auto;border-bottom:1px solid var(--line);align-items:center}}.made thead{{display:none}}.made td,.made th{{border:0}}.made .from{{grid-column:2/-1;padding-top:0}}}}
@media print{{:root{{--bg:#fff;--panel:#fff;--line:#bbb;--text:#000;--soft:#444;--mark:#004a99}}.drive,tr{{break-inside:avoid}}}}
/*ICONS*/</style></head><body><main>
<h1>Wormhole drives: what they cost to build</h1><p>Parts marked <em style="margin:0">Fabricator</em> can be made nowhere else. Reach, power and cooling are the standard settings; a server may have changed them. Only one drive works on a ship.</p>
<div class="drives">{"".join(drive(d) for d in DRIVES)}</div>
<h2 class="big">Ore to mine for each drive</h2><div class="wrap"><table><thead><tr><th colspan="2">Ore, in kg</th>{"".join(f'<th class="num" scope="col">{e(d["name"].split()[0])}</th>' for d in DRIVES)}</tr></thead><tbody>{ore}</tbody><tfoot><tr><td></td><th scope="row">All together</th>{total}</tr></tfoot></table></div>
<h2 class="big">How each part is made</h2><div class="wrap"><table class="made"><thead><tr><th colspan="2">Part</th><th>Made in</th><th>From</th></tr></thead><tbody>{made}</tbody></table></div>
</main></body></html>'''
page = page.replace("/*ICONS*/", "".join(f".{k}{{background-image:url(data:image/png;base64,{v})}}" for k, v in used.items()))
out = pathlib.Path(sys.argv[1]); out.write_text(page, encoding="utf-8")
print(out, f"{len(page) // 1024} KB;", *(f'{d["key"]}: {n(sum(d["ore"].values()))} kg ore' for d in DRIVES))
