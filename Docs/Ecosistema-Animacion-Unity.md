# Ecosistema de animación de Unity

Verificado en Windows con Unity 6000.6.0f1, Codex CLI 0.162.1 y Unity CLI 1.0.1. La [skill del proyecto](../.agents/skills/unity-animation-director/SKILL.md) y [AGENTS.md](../AGENTS.md) definen el protocolo. Las rutas `~/.agents` se resuelven en la cuenta que ejecuta Codex.

## Skills y editor

| Skill o herramienta | Disponibilidad y alcance |
| --- | --- |
| `unity-animation-director` | `.agents/skills/unity-animation-director`, con 14 referencias. Coordina inspección, elección de técnica y validación en Unity. El validador de Skill Creator pasó. |
| `scenario-unity-animation` y `scenario-unity-expert` | Copias preexistentes en `.agents/skills` y `~/.agents/skills`. Los SKILL.md de cada par coinciden. Usa la copia del proyecto para consultas sobre rigging, transiciones, cámaras y metodología de editor. |
| `scenario-unity-gameplay` | Instalada en `.agents/skills/scenario-unity-gameplay`. Cubre física, controlador y diagnóstico de sistemas. |
| `scenario-unity-architecture`, `scenario-unity-performance`, `scenario-unity-vfx` | Verificadas en `~/.agents/skills`. Úsalas para ciclo de vida y responsabilidades, perfilado y sincronización de efectos, respectivamente. |
| `unity-animation` | Verificada en `.agents/skills/unity-animation` desde Awesome Gamedev Agent Skills, revisión `93d39af`. Para Animator, capas, transiciones y root motion. |
| `procedural-animation-ik` | Instalada en `.agents/skills/procedural-animation-ik` desde SkillForge, revisión `1a70cd4`. Declara Unity >= 6.0 y su generador Python carece de requisitos externos declarados. Los ejemplos de `OnAnimatorIK` necesitan un Animator con Avatar humanoide válido y el pase IK habilitado. El generador y sus plantillas de ejemplo quedan como material de consulta. |
| `unity:using-unity` | Plugin `unity@openai-curated-remote` 0.1.10-beta, en el caché de Codex. Su índice y guías incluyen Unity CLI, inspección del editor y el ciclo de verificación en Play Mode. |
| Unity CLI y Coplay Unity MCP | `unity status` encontró esta instancia. MCP leyó estado y consola y ejecutó comprobaciones en el editor. Usar una sola vía para cambios de estado que puedan interferir entre sí. |

Las copias de proyecto de Scenario verificadas corresponden a `0a105d2` en `skills-lock.json`. Las guías se probaron upstream con Unity 6.3 y parte de su automatización requiere módulos Scenario AgentKit `ut_*`. Aquí sirven como referencias y el proyecto usa sus conexiones de Unity CLI y Coplay para automatizar. SkillForge también publica `advanced-character-controller` y `cinemachine-specialist`. El primero solapa el controlador y la guía de Gameplay, y el segundo es pertinente si se incorpora Cinemachine. [Scenario Unity](https://github.com/scenario-labs/skills/tree/0a105d211a153584e697583b1f33d3562bcd6ab9/skills/game-engines/unity) · [Awesome Gamedev Agent Skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/tree/93d39af1870675611f2542b4aa417cd42b2314a0/skills/unity/unity-animation) · [Unity SkillForge](https://github.com/nlelouche/Unity-SkillForge/tree/1a70cd43ffc49cf0255ca8a1dffba66c3e72900a/.agent/skills) · [Plugin oficial](https://docs.unity.com/en-us/ai/unity-plugin/about-unity-plugin) · [Coplay Unity MCP](https://github.com/CoplayDev/unity-mcp)

El instalador listó las skills de proyecto y una instancia nueva de Codex confirmó nueve skills habilitadas y el plugin oficial activo. Para que Codex leyera la cabecera de `procedural-animation-ik`, se guardó su `SKILL.md` en UTF-8 sin BOM. Una actualización de esa copia puede volver a introducir el BOM. Abre una sesión nueva de Codex para renovar el catálogo de skills de una sesión previa.

## Paquetes y APIs

| Tecnología | Estado y decisión |
| --- | --- |
| Animator y Mecanim | Disponibles en el módulo de animación integrado. Usar para clips, avatares y capas de personajes que los necesiten. El jugador actual conserva su pose procedural. |
| Playables y Animation Jobs | Tipos `PlayableGraph` e `IAnimationJob` verificados en el editor. Usar Playables para composición explícita o Animation Jobs para restricciones o una carga de pose medida. |
| Timeline | `com.unity.timeline` 6.6.0 consta en el manifiesto y la asamblea `Unity.Timeline` estaba cargada. Disponible para secuencias y eventos de autoría. |
| Animation Rigging | Paquete oficial en el catálogo de Unity 6.6. Considerar cuando un rig requiera constraints de autoría o cadenas reutilizables. El solver actual cubre este ajuste de contactos y braceo. |
| Cinemachine | Paquete oficial en el catálogo de Unity 6.6. Considerar para mezclar cámaras o dirigir secuencias. El laboratorio actual ya brinda una vista de revisión. |
| DOTween | Considerar la edición estándar cuando exista una colección de transiciones que justifique una dependencia. Su licencia admite uso comercial y DOTween Pro tiene licencia aparte. |

La instalación de skills no requiere cambios en `Packages/manifest.json`. [Animation Rigging](https://docs.unity.com/en-us/engine/6000.6/manual/packages-list/packages-all/pack-core/com-unity-animation-rigging) · [Cinemachine](https://docs.unity.com/en-us/engine/6000.6/manual/packages-list/packages-all/pack-core/com-unity-cinemachine) · [Licencia de DOTween](https://dotween.demigiant.com/license.php)
