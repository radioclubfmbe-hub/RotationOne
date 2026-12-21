# 0.6.38 — Responsive Planner

- Voortgang wordt nu per uur én per variant bijgewerkt, niet pas na een volledige dagvariant.
- WPF krijgt vóór de planning tijd om de progressbar en annuleerknop te tekenen.
- Na elk uur wordt de interface vrijgegeven zodat annulering direct kan worden verwerkt.
- ETA gebruikt nu 24 uurstappen per variant.
- Dubbele rekenlus verwijderd: `PlanningVariants` werd eerder zowel op dagniveau als opnieuw per kandidaat uitgevoerd.
- UI-toegang vanuit stille `PlanHour(..., false)`-runs verwijderd.
