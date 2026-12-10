# Instrucciones para Claude Code

[AGENTS.md](AGENTS.md) es la referencia compartida entre agentes y prevalece sobre este archivo. Léelo primero junto con los documentos que indica, empezando por [docs/HANDOFF.md](docs/HANDOFF.md). Aquí solo figuran indicaciones adicionales para Claude Code.

- Comunícate con el usuario en español. Informa qué se implementó, qué se corrigió, qué pruebas se ejecutaron con su resultado real, qué queda pendiente y qué decisiones necesitan su intervención.
- El desarrollo puede alternar entre Claude Code y Codex. No guardes contexto solo en la conversación: mantén `docs/HANDOFF.md` al día tras cada bloque de trabajo, y registra avances en `docs/PROGRESS.md`, decisiones en `docs/DECISIONS.md` y bloqueos o validaciones en `docs/TECHNICAL_PENDING.md`.
- Desde el 2026-12-08 el trabajo es la etapa de rediseño (fases R0–R18): el progreso, las decisiones y los pendientes de esa etapa van en `docs/redesign/` (ver la sección correspondiente de AGENTS.md). Detente al terminar cada fase R. «Continúa con la siguiente fase» sigue el protocolo de `docs/redesign/REDESIGN_MASTER.md` (sección 2 ter); como máximo cinco capturas por fase.
- Antes de empezar, revisa `git status` y `git log`. Si hay cambios sin confirmar de una sesión anterior, compruébalos con build y pruebas antes de confirmarlos en un commit propio, separado del trabajo nuevo.
- Durante las fases R ejecuta solo las pruebas relacionadas con la fase (`Test.ps1 -Filter …`, regresión con mando sin ventana si toca la interfaz); la batería completa y `-Desktop` solo cuando corresponda (D-PLAN-03, ver AGENTS.md).
- Usa siempre los scripts de `scripts/`: herramientas, SDK y paquetes NuGet viven en `.tools/` (ver `scripts/Common.ps1`). No uses un `dotnet` o Godot del sistema. Flujo habitual: `scripts/Build.ps1 -Restore`, `scripts/Test.ps1 -Desktop` y, al cerrar un incremento, `scripts/Package.ps1`.
- Una funcionalidad solo se declara verificada si se ejecutaron el build y las pruebas en Windows. Si el entorno no permite ejecutarlas, márcala como "implementada sin verificar" en PROGRESS.
- Cada cambio de interfaz debe mantener la regresión con mando simulado de `ProfilesScreen.Smoke.cs` y funcionar desde Cuadrícula, Librero y XMB. Los textos visibles necesitan español e inglés.
- Los commits son locales y coherentes por incremento. No hagas push, releases ni publicaciones.
