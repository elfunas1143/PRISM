# Archivo histórico

No es lectura habitual: consúltalo solo si una tarea concreta necesita el detalle original (texto literal de una especificación, motivo de una decisión, verificación de una fase). Lo vigente está consolidado en `docs/` (ver [AGENTS.md](../../AGENTS.md)). Los enlaces internos de estos documentos apuntan a la estructura antigua y pueden estar rotos.

## Conservado aquí

| Documento | Contenido |
| --- | --- |
| [INITIAL_PROMPT.md](INITIAL_PROMPT.md) | Especificación inicial completa del proyecto (fases 0–12). |
| [DECISIONS.md](DECISIONS.md) | Decisiones de las fases originales 0–12. |
| [redesign/REDESIGN_MASTER.md](redesign/REDESIGN_MASTER.md) | Requisitos generales del rediseño y especificaciones de R1–R3. |
| [redesign/REDESIGN_DECISIONS.md](redesign/REDESIGN_DECISIONS.md) | Decisiones D-R0-01 a D-R18-03 y D-PLAN-01 a 03, con su motivo. |
| [redesign/REDESIGN_AUDIT.md](redesign/REDESIGN_AUDIT.md) | Auditoría e inventario de pantallas y funciones de R0. |
| `redesign/R0.md` … `R18.md`, `R4.1.md`, `R4.2-*.md` | Especificación literal del usuario de cada fase (apartado 2), diseño implementado, pruebas, capturas y limitaciones. |
| `redesign/screenshots/` | Últimas capturas de referencia por sistema: R3 (Cuadrícula), R4.2 (formatos físicos), R5–R18. |

## Retirado (recuperable con Git)

Eliminados el 2026-12-10 porque su contenido vigente está consolidado en `docs/`. Recupera cualquiera con `git show 9e5d20f:<ruta>` (por ejemplo `git show 9e5d20f:docs/PROGRESS.md`).

- `docs/PROGRESS.md`, `docs/ROADMAP.md`, `docs/PHASE_0.md` … `PHASE_12.md`: registro y matrices de verificación de las fases originales.
- `docs/TECHNICAL_PENDING.md`, `docs/redesign/REDESIGN_PENDING.md`: sustituidos por `docs/PENDING.md`.
- `docs/redesign/REDESIGN_PROGRESS.md`, `REDESIGN_ROADMAP.md`: registro y plan del rediseño.
- `docs/PROJECT.md`, `REQUIREMENTS.md`, `INTERFACE_GRID.md`, `INTERFACE_SHELF.md`, `INTERFACE_XMB.md`, `LIBRARY.md`, `MODELS_3D.md`, `MULTIMEDIA.md`, `MUSIC_LIBRARY.md`, `VIDEO_PLAYER.md`, `WINDOWS.md`, `COMMUNITY_CONTENT.md`, `DEPENDENCIES.md`: requisitos originales por sistema, sustituidos por `DESIGN_SPEC.md` y `ARCHITECTURE.md`.
- `docs/redesign/screenshots/R1`, `R2`, `R4`, `R4.1`: capturas de etapas superadas.
- `scripts/MigrateUserData.ps1`: migración única de R1 (`git show f1bfeb3^:scripts/MigrateUserData.ps1`).
