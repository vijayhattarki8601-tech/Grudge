# AI Log – GRUDGE

This log records how AI was used to build GRUDGE: what I asked for, what the AI produced, and what I kept, changed or rejected, and why.
AI tool: Claude (Anthropic). Engine and integration: Unity 6.3 LTS, done by me.

| # | Date | What I asked AI for | What it produced | What I kept / changed / rejected, and why |
|---|---|---|---|---|
| 1 | 26 Nov | Brainstorm prototype concepts for a shooter studio, with an AI angle and a D1 hook | 3 concepts; recommended an arena shooter with an adaptive Nemesis | Picked it. Pushed back on a 3D first-person version: I play mostly FPS/TPS, but top-down makes the Nemesis's prediction *visible*, which is the core "aha" moment. |
| 2 | 28 Nov | First C# scripts: player movement and dash, mouse aim, shooting, bullets, health | `PlayerController`, `PlayerShooter`, `Bullet`, `Health` | _Fill in after testing: tuning values changed, bugs found, anything rewritten._ |

## Notes
- Design decisions (what the Nemesis learns, the D1 hook, scope cuts) are mine. AI was used as a fast pair-programmer and sparring partner.
- Every number in the writeup that comes from playtests is real data from people who played the build.
