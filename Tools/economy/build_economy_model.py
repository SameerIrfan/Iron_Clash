"""
Builds Docs/economy/IronClash-Economy-Model.xlsx (workflow Phase 1: economy model).

  python Tools/economy/build_economy_model.py

Sheets:
  Read Me            purpose, legend, findings, how to use
  Assumptions        every input in its own cell (blue = input, yellow = key lever)
  30-Day Coin Flow   live formulas: income, repairs, coins left for upgrades, upgrade progress, chart
  Repair Sim         raw output of DotNet/EconomySim (Docs/economy/repair-sim.csv)
  Scenario Summary   formulas over Repair Sim: waiting, starter use and repair share per scenario, charts
"""
import csv
import os

from openpyxl import Workbook
from openpyxl.chart import BarChart, LineChart, Reference
from openpyxl.comments import Comment
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CSV_PATH = os.path.join(ROOT, "Docs", "economy", "repair-sim.csv")
OUT = os.path.join(ROOT, "Docs", "economy", "IronClash-Economy-Model.xlsx")

FONT = "Arial"
BLUE = Font(name=FONT, color="0000FF")
BLACK = Font(name=FONT, color="000000")
GREEN = Font(name=FONT, color="008000")
BOLD = Font(name=FONT, bold=True)
TITLE = Font(name=FONT, bold=True, size=14)
SECTION = Font(name=FONT, bold=True, size=11, color="FFFFFF")
SECTION_FILL = PatternFill("solid", start_color="2B2F36")
KEY_FILL = PatternFill("solid", start_color="FFFF00")
HEADER_FILL = PatternFill("solid", start_color="D9D9D9")
THIN = Side(style="thin", color="BFBFBF")
BOX = Border(top=THIN, bottom=THIN, left=THIN, right=THIN)
WRAP = Alignment(wrap_text=True, vertical="top")

COINS = '#,##0;(#,##0);"-"'
PCT = '0.0%;(0.0%);"-"'
DEC2 = '0.00'


def style_all(ws):
    for row in ws.iter_rows():
        for c in row:
            if c.font is None or c.font.name != FONT:
                c.font = Font(name=FONT, bold=c.font.bold if c.font else False, color=c.font.color if c.font else None,
                              size=c.font.size if c.font else 10)


def section(ws, row, text, width=4):
    ws.cell(row=row, column=1, value=text).font = SECTION
    for col in range(1, width + 1):
        ws.cell(row=row, column=col).fill = SECTION_FILL


def build():
    wb = Workbook()

    # ------------------------------------------------------------------ Assumptions
    a = wb.active
    a.title = "Assumptions"
    a.column_dimensions["A"].width = 46
    a.column_dimensions["B"].width = 14
    a.column_dimensions["C"].width = 14
    a.column_dimensions["D"].width = 16
    a.column_dimensions["E"].width = 70
    a["A1"] = "IRON CLASH economy model: assumptions"
    a["A1"].font = TITLE
    a["A2"] = "Blue = input you can change. Yellow = key design lever. Black = formula. Notes say where each number comes from."
    a["A2"].font = Font(name=FONT, italic=True, color="595959")

    rows = {}

    def inp(row, label, value, fmt=None, note="", key=False, name=None):
        a.cell(row=row, column=1, value=label).font = BLACK
        c = a.cell(row=row, column=2, value=value)
        c.font = BLUE
        if fmt:
            c.number_format = fmt
        if key:
            c.fill = KEY_FILL
        a.cell(row=row, column=5, value=note).font = Font(name=FONT, color="595959")
        if name:
            rows[name] = f"Assumptions!$B${row}"

    section(a, 4, "Player behaviour", 5)
    inp(5, "Sessions per day", 3, "0", "Assumption: an engaged early player (morning, lunch, evening).", name="sessions")
    inp(6, "Quick Matches per session", 5, "0", "Assumption. A match cycle (queue, fight, results) is about 2.5 minutes.", name="mps")
    inp(7, "Win rate", 0.5, PCT, "Matchmaking includes robot condition in the power rating (GDD 9.1), so about 50%.", name="win")

    section(a, 9, "Match and daily rewards", 5)
    inp(10, "Coins per win", 120, COINS, "Source: Core MatchRewards.Coins (Quick Match win).", name="cwin")
    inp(11, "Coins per loss", 40, COINS, "Source: Core MatchRewards.Coins (Quick Match loss).", name="closs")
    inp(12, "Average Final Blow bonus per win", 25, COINS, "Source: Core MatchRewards (Excellent = 25; Good 10, Perfect 50).", name="cbonus")
    inp(13, "Daily login coins", 100, COINS, "Assumption: average of the 7-day login calendar.", name="login")
    inp(14, "Daily free spin, average coins", 80, COINS, "Assumption: expected value of the free spin's coin rewards.", name="spin")

    section(a, 16, "Persistent damage", 5)
    inp(17, "Winner's remaining health after a fight", 0.22, PCT,
        "Source: Docs/balance/balance-report.md (7,280 simulated fights between equal robots).", name="winrem")
    inp(18, "Loser's remaining health after a fight", 0.0, PCT, "Knockouts end at 0 health; 100% of simulated fights ended by knockout.", name="loserem")
    inp(19, "Share of fight damage that stays on the robot", 0.5, PCT,
        "KEY LEVER. GDD as written = 100%. Recommended 50% (see Scenario Summary).", key=True, name="persist")
    inp(20, "Share of matches played on the free starter robot", 0.46, PCT,
        "Source: Repair Sim, scenarios C-E (46%). Starter repairs are free, so these matches cost no coins.", name="starter")

    section(a, 22, "Repair costs", 5)
    inp(23, "Average max health of robots used", 2800, "#,##0",
        "Source: Core GameData after the Phase 1 balance pass (Dart 2,300 / Anvil 2,850 / Riveter 3,000 / Bulwark 3,150).", name="hp")
    inp(24, "Repair coins per health point", 0.085, "0.000",
        "Source: Core Repair.CoinsPerHp (Common 0.07, Uncommon 0.10); early collections are mostly these two.", key=True, name="cphp")

    section(a, 26, "Upgrade costs (source: Core Upgrades)", 5)
    inp(27, "Cost growth per level", 1.25, "0.00", "Source: Core Upgrades.CostGrowth. Each level costs 25% more than the one before.", name="growth")
    for col, h in zip("ABCD", ["Tier", "Base cost (coins)", "Max level", "Cost to max (coins)"]):
        c = a[f"{col}28"]
        c.value = h
        c.font = BOLD
        c.fill = HEADER_FILL
    tiers = [("Common", 400, 5), ("Uncommon", 700, 8), ("Rare", 1200, 12), ("Epic", 2000, 16)]
    for i, (t, base, mx) in enumerate(tiers):
        r = 29 + i
        a[f"A{r}"] = t
        a[f"A{r}"].font = BLACK
        a[f"B{r}"] = base
        a[f"B{r}"].font = BLUE
        a[f"B{r}"].number_format = COINS
        a[f"C{r}"] = mx
        a[f"C{r}"].font = BLUE
        # Geometric series: base * (g^max - 1) / (g - 1)
        a[f"D{r}"] = f"=B{r}*($B$27^C{r}-1)/($B$27-1)"
        a[f"D{r}"].number_format = COINS
        a[f"D{r}"].font = BLACK
        rows[f"base_{t}"] = f"Assumptions!$B${r}"
        rows[f"max_{t}"] = f"Assumptions!$C${r}"
        rows[f"tomax_{t}"] = f"Assumptions!$D${r}"
    a["E29"] = "Material costs are left out of this coin model."
    a["E29"].font = Font(name=FONT, color="595959")

    # ------------------------------------------------------------------ 30-Day Coin Flow
    f = wb.create_sheet("30-Day Coin Flow")
    for col, w in zip("ABCDEFGH", [44, 14, 14, 16, 16, 18, 18, 18]):
        f.column_dimensions[col].width = w
    f["A1"] = "30-day coin flow for one player (formulas from Assumptions)"
    f["A1"].font = TITLE

    section(f, 3, "Per day", 3)
    kpis = [
        ("Matches per day", f"={rows['sessions']}*{rows['mps']}", "0"),
        ("Average coins per match", f"={rows['win']}*({rows['cwin']}+{rows['cbonus']})+(1-{rows['win']})*{rows['closs']}", COINS),
        ("Coins earned per day", "=B4*B5+" + rows["login"] + "+" + rows["spin"], COINS),
        ("Health lost per match that stays (share of max)",
         f"={rows['persist']}*({rows['win']}*(1-{rows['winrem']})+(1-{rows['win']})*(1-{rows['loserem']}))", PCT),
        ("Repair coins per day", f"=B4*(1-{rows['starter']})*B7*{rows['hp']}*{rows['cphp']}", COINS),
        ("Share of income spent on repairs", "=IF(B6>0,B8/B6,0)", PCT),
        ("Coins left for upgrades per day", "=B6-B8", COINS),
    ]
    for i, (label, formula, fmt) in enumerate(kpis):
        r = 4 + i
        f[f"A{r}"] = label
        f[f"A{r}"].font = BLACK
        f[f"B{r}"] = formula
        f[f"B{r}"].number_format = fmt
        f[f"B{r}"].font = GREEN if "Assumptions!" in formula and "B" not in formula.split("Assumptions")[0][1:] else BLACK
    f["C9"] = "Target: 35-55%"
    f["C9"].font = Font(name=FONT, italic=True, color="595959")
    f["B9"].comment = Comment("Design target: repairs should matter but leave roughly half of income for upgrades.", "Claude")

    hdr_row = 12
    headers = ["Day", "Coins earned", "Repair coins", "Left for upgrades", "Cumulative for upgrades",
               "Common robots fully upgraded", "Rare robot levels affordable", "Epic robot levels affordable"]
    for i, h in enumerate(headers):
        c = f.cell(row=hdr_row, column=i + 1, value=h)
        c.font = BOLD
        c.fill = HEADER_FILL
        c.alignment = WRAP
        c.border = BOX
    for d in range(1, 31):
        r = hdr_row + d
        f[f"A{r}"] = d
        f[f"B{r}"] = "=$B$6"
        f[f"C{r}"] = "=$B$8"
        f[f"D{r}"] = f"=B{r}-C{r}"
        f[f"E{r}"] = f"=D{r}" if d == 1 else f"=E{r - 1}+D{r}"
        f[f"F{r}"] = f"=IF({rows['tomax_Common']}>0,E{r}/{rows['tomax_Common']},0)"
        # Levels L with base*(g^L-1)/(g-1) <= savings  =>  L = INT(LN(savings*(g-1)/base + 1)/LN(g)), capped at max.
        for col, tier in (("G", "Rare"), ("H", "Epic")):
            f[f"{col}{r}"] = (f"=MIN({rows['max_' + tier]},INT(LN(MAX(E{r},0)*({rows['growth']}-1)/{rows['base_' + tier]}+1)"
                              f"/LN({rows['growth']})))")
        for col, fmt in zip("ABCDEFGH", ["0", COINS, COINS, COINS, COINS, "0.0", "0", "0"]):
            f[f"{col}{r}"].number_format = fmt
            f[f"{col}{r}"].font = BLACK
            f[f"{col}{r}"].border = BOX
    f["A44"] = ("Reading: 'Rare robot levels affordable' assumes every coin left after repairs goes into one Rare robot. "
                "Levels after the first few need materials too, which this coin model leaves out.")
    f["A44"].font = Font(name=FONT, italic=True, color="595959")

    chart = LineChart()
    chart.title = "Coins saved for upgrades over 30 days"
    chart.y_axis.title = "Coins"
    chart.x_axis.title = "Day"
    chart.height, chart.width = 8, 18
    chart.add_data(Reference(f, min_col=5, min_row=hdr_row, max_row=hdr_row + 30), titles_from_data=True)
    chart.set_categories(Reference(f, min_col=1, min_row=hdr_row + 1, max_row=hdr_row + 30))
    chart.legend = None
    chart.roundedCorners = False
    chart.title.overlay = False
    chart.x_axis.title.overlay = False
    chart.y_axis.title.overlay = False
    chart.x_axis.delete = False
    chart.y_axis.delete = False
    f.add_chart(chart, "J3")

    # ------------------------------------------------------------------ Repair Sim (data)
    s = wb.create_sheet("Repair Sim")
    with open(CSV_PATH, newline="") as fh:
        data = list(csv.reader(fh))
    s["A1"] = ("Source: DotNet/EconomySim (200 simulated players per scenario, 30 days, Core repair rules). "
               "Values are averages per player per day. Regenerate with: dotnet run -c Release --project DotNet/EconomySim")
    s["A1"].font = Font(name=FONT, italic=True, color="595959")
    pretty = {
        "scenario": "Scenario", "day": "Day", "robots_owned": "Robots owned", "matches_wanted": "Matches wanted",
        "matches_played": "Matches played", "wins": "Wins", "wait_minutes": "Waiting (min)",
        "sessions_cut_short_per_day": "Sessions cut short", "ads_used": "Ads used for repairs",
        "coins_earned": "Coins earned", "repair_coins": "Repair coins spent", "repair_demand": "Repair cost of damage taken",
        "starter_matches": "Matches on starter robot", "coin_balance": "Coin balance (end of day)",
        "reward_coins": "Coins from level, achievement, first-win and streak rewards", "level": "Player level (end of day)",
    }
    header = data[0]
    for j, h in enumerate(header):
        c = s.cell(row=3, column=j + 1, value=pretty.get(h, h))
        c.font = BOLD
        c.fill = HEADER_FILL
        c.alignment = WRAP
    for i, row in enumerate(data[1:]):
        for j, v in enumerate(row):
            val = v if j == 0 else float(v)
            if j > 0 and float(v).is_integer():
                val = int(float(v))
            c = s.cell(row=4 + i, column=j + 1, value=val)
            c.font = BLUE if j > 0 else BLACK
    s.column_dimensions["A"].width = 58
    for j in range(2, len(header) + 1):
        s.column_dimensions[get_column_letter(j)].width = 13
    last = 3 + len(data) - 1
    col = {h: get_column_letter(j + 1) for j, h in enumerate(header)}

    # ------------------------------------------------------------------ Scenario Summary
    m = wb.create_sheet("Scenario Summary")
    m["A1"] = "What each persistent-damage design costs players (averages over 30 days, from Repair Sim)"
    m["A1"].font = TITLE
    sheaders = ["Scenario", "Waiting (min per day)", "Sessions cut short (per day)", "Matches on starter (per day)",
                "Repair coins (per day)", "Coins earned (per day)", "Share of income on repairs", "Coin balance on day 30"]
    for j, h in enumerate(sheaders):
        c = m.cell(row=3, column=j + 1, value=h)
        c.font = BOLD
        c.fill = HEADER_FILL
        c.alignment = WRAP
        c.border = BOX
    scenarios = []
    for row in data[1:]:
        if row[0] not in scenarios:
            scenarios.append(row[0])
    rng = lambda h: f"'Repair Sim'!${col[h]}$4:${col[h]}${last}"
    srng = f"'Repair Sim'!$A$4:$A${last}"
    for i, sc in enumerate(scenarios):
        r = 4 + i
        m[f"A{r}"] = sc
        m[f"B{r}"] = f"=AVERAGEIFS({rng('wait_minutes')},{srng},$A{r})"
        m[f"C{r}"] = f"=AVERAGEIFS({rng('sessions_cut_short_per_day')},{srng},$A{r})"
        m[f"D{r}"] = f"=AVERAGEIFS({rng('starter_matches')},{srng},$A{r})"
        m[f"E{r}"] = f"=AVERAGEIFS({rng('repair_coins')},{srng},$A{r})"
        m[f"F{r}"] = f"=AVERAGEIFS({rng('coins_earned')},{srng},$A{r})"
        m[f"G{r}"] = f"=IF(F{r}>0,E{r}/F{r},0)"
        m[f"H{r}"] = f"=SUMIFS({rng('coin_balance')},{srng},$A{r},{rng('day')},30)"
        for c, fmt in zip("BCDEFGH", ["0.0", "0.00", "0.0", COINS, COINS, PCT, COINS]):
            m[f"{c}{r}"].number_format = fmt
            m[f"{c}{r}"].font = GREEN
        m[f"A{r}"].font = BLACK
        for c in "ABCDEFGH":
            m[f"{c}{r}"].border = BOX
    m.column_dimensions["A"].width = 60
    for c in "BCDEFGH":
        m.column_dimensions[c].width = 16
    m.row_dimensions[3].height = 45

    nrow = 4 + len(scenarios) + 1
    notes = [
        "How to read this:",
        "- Waiting: minutes per day a player has no robot able to fight. Matches on starter: how much play falls back on the free starter robot.",
        "- With every match ending in a knockout and winners keeping about 21% health, nearly every match leaves a robot Critical when all damage persists.",
        "- A starter robot that repairs free in 2 minutes hides the waiting, but then most matches are played on the starter and other robots matter less.",
        "- Recommendation: keep 50% of fight damage on the robot and cap the starter's free repair at 10 minutes. Waiting drops to about zero and starter use roughly halves.",
    ]
    for i, t in enumerate(notes):
        m[f"A{nrow + i}"] = t
        m[f"A{nrow + i}"].font = BOLD if i == 0 else Font(name=FONT, color="404040")

    bar = BarChart()
    bar.type = "bar"
    bar.title = "Waiting per day (minutes)"
    bar.height, bar.width = 7, 16
    bar.add_data(Reference(m, min_col=2, min_row=3, max_row=3 + len(scenarios)), titles_from_data=True)
    bar.set_categories(Reference(m, min_col=1, min_row=4, max_row=3 + len(scenarios)))
    bar.legend = None
    bar.roundedCorners = False
    bar.title.overlay = False
    bar.x_axis.delete = False
    bar.y_axis.delete = False
    m.add_chart(bar, f"A{nrow + len(notes) + 2}")

    bar2 = BarChart()
    bar2.type = "bar"
    bar2.title = "Matches per day on the free starter robot (of 15)"
    bar2.height, bar2.width = 7, 16
    bar2.add_data(Reference(m, min_col=4, min_row=3, max_row=3 + len(scenarios)), titles_from_data=True)
    bar2.set_categories(Reference(m, min_col=1, min_row=4, max_row=3 + len(scenarios)))
    bar2.legend = None
    bar2.roundedCorners = False
    bar2.title.overlay = False
    bar2.x_axis.delete = False
    bar2.y_axis.delete = False
    m.add_chart(bar2, f"E{nrow + len(notes) + 2}")

    # ------------------------------------------------------------------ Read Me
    r = wb.create_sheet("Read Me", 0)
    r.column_dimensions["A"].width = 120
    lines = [
        ("IRON CLASH economy model (workflow Phase 1)", TITLE),
        ("", None),
        ("Purpose: check that persistent damage and repairs (GDD sections 3.3 and 7) feel meaningful without long waits, "
         "and that players keep enough coins to upgrade.", None),
        ("", None),
        ("Legend", BOLD),
        ("Blue text = input you can change.   Yellow fill = key design lever.   Black = formula.   Green = formula reading another sheet.", None),
        ("", None),
        ("How to use", BOLD),
        ("1. Change inputs on Assumptions. 30-Day Coin Flow recalculates (repair share, coins left for upgrades, upgrade progress).", None),
        ("2. Scenario Summary compares persistent-damage designs simulated by DotNet/EconomySim; its Repair Sim data refreshes when the simulation is rerun.", None),
        ("3. To rebuild this file after rerunning the simulations: python Tools/economy/build_economy_model.py", None),
        ("", None),
        ("Findings for sign-off (Phase 1 gate G1)", BOLD),
        ("- Fights end by knockout and winners keep about 22% health, so with 100% persistent damage almost every match leaves a robot Critical.", None),
        ("- As written, the free 2-minute starter repair hides the waiting, but most matches move onto the starter robot, which undercuts owning several robots.", None),
        ("- Recommended: 50% of fight damage stays on the robot; starter repairs free but take up to 10 minutes. Simulated waiting is about zero and starter use halves.", None),
        ("- Repair rates were lowered so repairs take about half of income (they took 75-100% before), and upgrade costs were raised: a Common robot now takes about 5 days to max, not under 2.", None),
        ("", None),
        ("Sources: Core game rules (Core/Runtime), Docs/balance/balance-report.md, Docs/economy/repair-sim.csv. All other inputs are assumptions, marked as such.", None),
    ]
    for i, (t, font) in enumerate(lines):
        c = r.cell(row=i + 1, column=1, value=t)
        c.font = font or Font(name=FONT)
        c.alignment = Alignment(wrap_text=True, vertical="top")

    for ws in wb.worksheets:
        for row in ws.iter_rows():
            for c in row:
                if c.value is not None and (c.font is None or c.font.name != FONT):
                    c.font = Font(name=FONT, bold=c.font.bold, italic=c.font.italic, color=c.font.color, size=c.font.size)

    # openpyxl stores no calculated values; make Excel and Sheets compute everything when the file opens.
    wb.calculation.fullCalcOnLoad = True
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    wb.save(OUT)
    print(OUT)


if __name__ == "__main__":
    build()
