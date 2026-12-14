# CampusBusDriver

Simulador técnico de conducción de autobús urbano ambientado en la Línea Campus de Cáceres (Extremadura), desarrollado sobre Unity 6 LTS y Universal Render Pipeline (URP). El proyecto implementa una arquitectura modular desacoplada inspirada en Clean Architecture y Domain-Driven Design (DDD), con física vehicular basada en `WheelCollider`, transmisión automática escalonada, tráfico urbano autónomo con navegación GPS, peatones interactivos, progresión de campaña anual, sistema de logros, soporte completo para teclado/ratón y mando, y modos cooperativos en pantalla dividida y en red local (LAN).

---

## 1. Concepto del Juego

En **CampusBusDriver** te pones al volante de un autobús urbano en la **Línea Campus de Cáceres**, recorriendo sus paradas reales en una campaña de **un año completo (260 jornadas laborales distribuidas en 52 semanas)**.

Cada jornada plantea un turno con horario asignado y condiciones propias del día (como lluvia, obras, huelgas o eventos en el campus) que alteran la demanda de pasajeros, la actividad peatonal y los límites de velocidad. El objetivo en cada recorrido es completar el servicio alcanzando la meta de pasajeros transportados sin descuidar la seguridad vial ni el confort de los viajeros: abrir y cerrar puertas en dársena, respetar los pasos de cebra, evitar colisiones o excesos de velocidad y mantener bajo control la barra de estrés del conductor.

Al finalizar cada turno, el desempeño se traduce en **reputación, estrellas, ingresos económicos y logros**. Con el dinero obtenido puedes mejorar el rendimiento del autobús en el taller (manejo, velocidad, aceleración, velocidad de puertas, comodidad y claxon) y personalizar su estética en el garaje 3D con nuevas pinturas y accesorios. Además, la experiencia puede disfrutarse en solitario o en **modo cooperativo** (pantalla dividida local o en red local LAN), coordinando dos autobuses para cubrir la demanda de la línea.

---

## 2. Stack Tecnológico

- **Motor**: Unity 6 (`6000.6.8f1 LTS`)
- **Render Pipeline**: Universal Render Pipeline (URP)
- **Sistema de Entrada**: Unity Input System (`com.unity.inputsystem` v1.20.1) con detección dinámica de dispositivo activo (`InputDeviceModeTracker`)
- **Interfaz de Usuario**: uGUI y TextMeshPro (SDF)
- **Red (Cooperativo LAN)**: Transporte propio TCP/UDP con descubrimiento en red local (`SocketLanTransport`)
- **Testing**: Unity Test Framework (`com.unity.test-framework` v1.6.0) basado en NUnit
- **Lenguaje**: C# (.NET Standard 2.1 / C# 9.0+)

---

## 3. Arquitectura de Ensamblados

El proyecto se estructura en cuatro ensamblados desacoplados con límites arquitectónicos estrictos:

```
CampusBusDriver
├── Assets/Scripts/Core/             -> CampusBusDriver.Core
│   └── (C# puro, sin dependencias de UnityEngine; noEngineReferences: true)
│       ├── Achievements/
│       ├── Coop/ (incluye Lan/)
│       ├── Domain/
│       ├── Economy/
│       ├── Events/
│       ├── Help/
│       ├── Incidents/
│       ├── Passengers/
│       ├── Pedestrians/
│       ├── Persistence/
│       ├── Powertrain/
│       ├── Progression/
│       ├── Reputation/
│       ├── Route/
│       ├── Shift/
│       ├── Stops/
│       ├── Stress/
│       ├── Traffic/
│       └── Tuning/
├── Assets/Scripts/Runtime/          -> CampusBusDriver.Runtime
│   └── (Adaptadores MonoBehaviour, física, red, audio e interfaz)
│       ├── Bus/
│       ├── Camera/
│       ├── Coop/
│       ├── Input/
│       ├── NPCs/
│       ├── Passengers/
│       ├── Pedestrians/
│       ├── Persistence/
│       ├── Progression/
│       ├── Session/
│       ├── Stops/
│       ├── Traffic/
│       ├── Tuning/
│       └── UI/ (incluye Components/)
├── Assets/Scripts/Editor/           -> CampusBusDriver.Editor
│   └── (Herramientas de escena, scaffolding UI, generación de iconos y live runner)
│       ├── Scaffolding/
│       └── Tooling/
└── Assets/Tests/EditMode/           -> CampusBusDriver.Tests.EditMode
    └── (Suite integral de pruebas unitarias e integración EditMode NUnit)
        ├── Coop/
        ├── Economy/
        ├── Incidents/
        ├── Passengers/
        ├── Pedestrians/
        ├── Powertrain/
        ├── Progression/
        ├── Reputation/
        ├── Route/
        ├── Runtime/
        ├── Shift/
        ├── Stops/
        ├── Traffic/
        └── Tuning/
```

### Principios de Diseño
- **Independencia del Motor (`CampusBusDriver.Core`)**: Toda la lógica de dominio (cálculo de paradas, ledger concurrente de pasajeros, motor de reputación, estrés, economía, calendario anual, logros, transmisión automática, simulación de tráfico, enrutado GPS A*, protocolo LAN y cruce peatonal) no referencia `UnityEngine.dll`, garantizando determinismo y pruebas rápidas.
- **Inmutabilidad y DTOs**: La comunicación entre el dominio y la capa `Runtime`/UI se realiza mediante snapshots y estructuras de datos de solo lectura.
- **Eventos Reactivos y Cero Asignaciones en Caliente**: Notificaciones por eventos para HUD, estrés, reputación, audio y cambio de dispositivo de entrada, junto con pooling de vehículos, rejillas espaciales XZ, caché de materiales SRP Batcher y buffers reutilizables.

---

## 4. Funcionalidades y Estado Actual del Proyecto

### Escenas Principales
- **`Assets/Scenes/MainMenuScene.unity`**: Menú principal completo con gestión multi-perfil, garaje 3D interactivo, tienda de mejoras y cosméticos, calendario semanal y anual desplegable, vitrina de trofeos y estrellas, estadísticas globales, ajustes de juego/audio/controles y lobby cooperativo (pantalla dividida y LAN).
- **`Assets/Scenes/CaceresCampusIntegrated.unity`**: Escena jugable integrada de la Línea Campus de Cáceres con 6 paradas, tráfico urbano autónomo, pasos de cebra, decoración urbana, iluminación URP estilizada, megafonía PA, música por turno y HUD completo.

### Conducción, Física y Cámara
- Física vehicular sobre `WheelCollider` en `BusController` con masa y centro de masas dinámicos según la ocupación (`BusOccupancyDynamics`).
- Transmisión automática escalonada (`D1`–`D5`, `N`, `R`), retardador hidráulico, freno de estacionamiento, marcha atrás contextual, limitador de velocidad por límite vial y recolocación de emergencia.
- Cámara orbital 360 grados con zoom suave y vista de cabina (`CameraFollow`).

### Pasajeros, Peatones y Tráfico Urbano Autónomo
- **Pasajeros y paradas**: Flujo concurrente de subida y bajada en dársena con contador diferencial en tiempo real (`+X / -Y`) y NPCs low-poly con paleta de materiales compartida compatible con SRP Batcher (`LowPolyNpcVisual`, `StopPassengerVisualizer`).
- **Peatones interactivos**: Pasos de cebra (`CrosswalkZone`, `PedestrianCrossingModel`) con detección de atropellos y huida inmediata hacia el bordillo más cercano al sonar el claxon.
- **Tráfico autónomo y GPS**: Simulación de vehículos urbanos con pooling (`TrafficSimulationManager`, `TrafficOccupancyIndex`), comportamiento en rotondas y transiciones, reacción al claxon y cálculo de ruta GPS dinámica en el minimapa (`TrafficGpsRoutePlanner`, `MinimapController`).

### Progresión, Economía, Estrés, Reputación y Logros
- **Campaña anual**: Calendario de 260 jornadas (52 semanas en 12 meses) con horarios variables por turno y eventos diarios deterministas que modifican reputación, demanda de pasajeros, actividad peatonal y límite de velocidad.
- **Estrés y reputación**: Barra cromática de estrés en tiempo real (verde/amarillo/rojo), claxon con enfriamiento configurable y motor de reputación de 4 componentes (pasajeros, incidentes, tiempo en zona roja y evento del día).
- **Economía, garaje 3D y guardado**: Liquidación por horas trabajadas, factor de reputación y bonus por pasajero extra; tienda con 6 mejoras de 5 niveles (Manejo, Velocidad, Aceleración, Puertas, Comodidad y Claxon), catálogo de pinturas y accesorios 3D en vivo en el garaje (`GarageBusShowcaseController`) y persistencia JSON atómica multi-perfil (`JsonSaveGameRepository`).
- **Estrellas y trofeos**: Sistema de calificación por estrellas al completar cada jornada, evaluación de logros con rareza y vitrina de trofeos en el menú principal.

### Multijugador Cooperativo (Pantalla Dividida y LAN)
- **Pantalla dividida local**: Dos autobuses simultáneos, asignación independiente de teclado/ratón o mando, HUD dividido con paneles independientes para jugador 1 y jugador 2, reserva compartida de pasajeros y ticket de resumen conjunto.
- **Cooperativo en red local (LAN)**: Transporte propio TCP/UDP (`SocketLanTransport`) con descubrimiento en red local y compatibilidad con Hamachi, lobby de creación y unión por IP y PIN de 4 dígitos, sincronización de poses/tráfico/HUD, equipamiento independiente del jugador 2, HUD híbrido sin pantalla dividida, pausa remota con dueño exclusivo y cierre autoritativo del host.

### Interfaz, Mando y Audio
- **Soporte dual (teclado/ratón y mando)**: Detección automática del dispositivo activo (`InputDeviceModeTracker`) con cambio dinámico de iconos en HUD y menús, navegación fiable por D-Pad y stick izquierdo, scroll dedicado con stick derecho, cambio de mes con `L1`/`R1` en el calendario anual, entrada de nombre compatible con mando (`GamepadFriendlyInputField`) y diagramas de controles interactivos.
- **Audio**: Locuciones de megafonía PA por parada, música según franja horaria del turno y avisos horarios.

---

## 5. Controles del Vehículo

El mapeo de controles utiliza el Unity Input System (`Assets/InputSystem_Actions.inputactions`), con soporte completo para teclado/ratón y mando:

| Acción | Teclado / Ratón | Mando |
| :--- | :--- | :--- |
| **Acelerar** | `W` / `Flecha Arriba` | `RT` (Gatillo derecho) |
| **Frenar / Marcha Atrás** | `S` / `Flecha Abajo` | `LT` (Gatillo izquierdo) |
| **Dirección** | `A` / `D` o `Flechas Izq / Der` | `Stick Izquierdo` |
| **Cámara / Zoom** | Ratón orbital / Rueda | `Stick Derecho` / `D-Pad Abajo` |
| **Abrir / Cerrar Puertas** | `E` | `Cuadrado` |
| **Claxon** | `H` | `Triángulo` |
| **Limitador de Velocidad** | `X` | `Cruz` |
| **Freno de Mano** | `Espacio` | `Círculo` |
| **Recolocar Autobús** | `R` | `D-Pad Arriba` |
| **Menú de Pausa** | `Esc` / `P` | `Start` |

---

## 6. Pruebas Unitarias (EditMode)

El repositorio cuenta con una batería de **más de 990 tests automatizados EditMode** en `Assets/Tests/EditMode/` (última regresión completa registrada: `992/993` en verde, con únicamente el fallo preexistente de la escena heredada `CaceresSceneTests.CaceresCampusScene_HasSixLineaCampusStops_AndSessionAndUI`), cubriendo dominio puro (`Core`), integración en escena (`[Category("Scene")]`), estrés de grafo real (`[Category("Stress")]`), UI/mando y suites completas de cooperativo en pantalla dividida y LAN (`Assets/Tests/EditMode/Coop/`).

### Ejecución de Tests
1. **Vía Unity Editor**:
   - Abrir el menú `Window` > `General` > `Test Runner`.
   - Seleccionar la pestaña **EditMode**.
   - Pulsar `Run All`.
2. **Vía LiveTestRunner**:
   - Ejecución en caliente mediante `CampusBusDriver.Editor.Tooling.LiveTestRunner.RunEditMode(...)` con soporte de filtros por suite, categoría (`Scene`, `Stress`) y exclusiones para pasadas rápidas.

---

## 7. Metodología Gitflow

El repositorio sigue un modelo estricto de ramas y convención de commits:

- **`main`**: Rama protegida de releases estables. No admite commits directos automatizados.
- **`develop`**: Rama troncal de integración continua donde convergen las características validadas.
- **Ramas de soporte**:
  - `feature/<nombre>`: Desarrollo de nuevas capacidades.
  - `fix/<nombre>`: Corrección de incidencias.
  - `docs/<nombre>`: Documentación técnica.
- **Fusiones**: Siempre mediante `git merge --no-ff` para preservar la topología de la historia.
- **Conventional Commits**: Formato obligatorio `<tipo>(<ámbito>): <descripción técnica concisa en imperativo> [(<ID_REQUISITO>)]`.
