# Handoff

Estado vivo para retomar el trabajo. **Se reescribe, no se acumula:** sustituye cada apartado con el estado actual. El historial está en Git.

- **Última tarea (2026-12-13).** Sobre la tornamesa del Librero se oculta el mini reproductor y una tarjeta bajo la del álbum (`ShelfRecordPlayer`) tiene línea de tiempo, Anterior, Reproducir/Pausa, Siguiente y volumen, solo para el ratón. La canción que suena se marca con iconos dibujados en vez de ▶/⏸ (también en la línea de la XMB). `LauncherMusic.ReloadAlbum` relee el álbum que suena al cambiar su arte o datos (gestor de recursos y editor de álbum), así el disco de la tornamesa, su color y la portada del mini reproductor se actualizan. El reproductor de vídeo sigue usando símbolos de texto.
- **Estado:** etapa de revisión y correcciones.
- **Cambios sin terminar:** ninguno. El portable verificado está en `build/portable-e9a64151/ProjectLauncher.exe`.
- **Bloqueos inmediatos:** ninguno.
- **Últimas pruebas.** Pasaron 64 pruebas de Librero y música y la regresión con mando, que ahora comprueba la tarjeta de controles, la ausencia del mini reproductor en la tornamesa y la relectura del álbum. El portable pasó sus comprobaciones. Sigue el fallo conocido de `YouTubeMusicTests.SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform`, que se excluyó del filtro, y el cierre `0xC0000409` del controlador AMD.
- **Siguiente tarea:** esperar los errores o cambios que el usuario comunique.
