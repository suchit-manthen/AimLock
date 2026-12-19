# AIM_LOCK

A personal, native Windows aim trainer built in **Unity 6 (URP, C#)** specifically for **Valorant, Counter-Strike 2, and Deadlock**.

## Goals
- **1:1 Sensitivity & FOV parity** across Valorant, CS2, and Deadlock using Windows raw mouse input.
- **Game-specific movement & accuracy rules** (CS2 counter-strafing / 34% accuracy threshold, Valorant deadzone braking, Deadlock shoulder camera & projectile tracking).
- **Realistic peek bots** (jiggle, wide swing, shoulder bait, crouch, jump, double peek, strafe duel).
- **Spray control training** with data-driven weapon recoil patterns and accuracy scoring.
- **Map-specific angle drills** on greyboxed bomb sites (starting with CS2 Mirage A, Dust2 A Long, Valorant Ascent A).

## Documentation
- [AIM_LOCK_Plan_Human.md](AIM_LOCK_Plan_Human.md) — Plain-English project plan, trade-offs, and roadmap.
- [AIM_LOCK_Technical_Spec_AI.md](AIM_LOCK_Technical_Spec_AI.md) — Full technical architecture, math formulas, JSON schemas, and milestone acceptance criteria.

## Tech Stack & Tools
- **Engine:** Unity 6 (`6000.7.0f1`) + Universal Render Pipeline (URP)
- **Language:** C# (.NET Standard 2.1)
- **Packages:** Input System, ProBuilder, glTFast, Newtonsoft Json, Unity Test Framework, UI Toolkit
- **3D Modeling:** Blender
- **Version Control:** Git + Git LFS

## Guardrails
- No extracted/redistributed third-party game assets. All maps are original greybox recreations.
- Any local map reference files must be placed in `/Reference/` (which is gitignored and never committed).
- All game-specific constants are stored as editable JSON files under `Assets/StreamingAssets/`.
