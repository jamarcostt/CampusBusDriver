# CampusBusDriver

Simulador técnico de conducción de autobús urbano ambientado en la Línea Campus de Cáceres (Extremadura), desarrollado sobre Unity 6 LTS. El proyecto implementa una arquitectura modular desacoplada inspirada en principios de Clean Architecture y Domain-Driven Design (DDD), con física vehicular realista basada en `WheelCollider`, transmisión automática con simulación de retardador hidráulico, gestión de pasajeros y sistema de reputación reactivo.

---

## 1. Stack Tecnológico

- **Motor**: Unity 6 (`6000.6.8f1 LTS`)
- **Render Pipeline**: Universal Render Pipeline (URP)
- **Sistema de Entrada**: Unity Input System (`com.unity.inputsystem` v1.20.1)
- **Testing**: Unity Test Framework (`com.unity.test-framework` v1.6.0) basado en NUnit
- **Lenguaje**: C# (.NET Standard 2.1 / C# 9.0+)

---

## 2. Arquitectura de Ensamblados

El proyecto se estructura en cuatro ensamblados desacoplados con límites arquitectónicos estrictos:

```
CampusBusDriver
├── Assets/Scripts/Core/             -> CampusBusDriver.Core
│   └── (Puro C#, sin dependencias de UnityEngine)
│       ├── Domain/
│       ├── Incidents/
│       ├── Passengers/
│       ├── Powertrain/
│       ├── Reputation/
│       ├── Route/
│       ├── Shift/
│       ├── Stops/
│       └── Tuning/
├── Assets/Scripts/Runtime/          -> CampusBusDriver.Runtime
│   └── (Adaptadores MonoBehaviour, física e interfaz)
│       ├── Bus/
│       ├── Camera/
│       ├── Input/
│       ├── Session/
│       ├── Stops/
│       ├── Tuning/
│       └── UI/
├── Assets/Scripts/Editor/           -> CampusBusDriver.Editor
│   └── (Herramientas, procedural track builders y tooling de testing)
│       ├── Scaffolding/
│       └── Tooling/
└── Assets/Tests/EditMode/           -> CampusBusDriver.Tests.EditMode
    └── (Suite integral de pruebas unitarias automatizadas NUnit)
        ├── Incidents/
        ├── Passengers/
        ├── Powertrain/
        ├── Reputation/
        ├── Route/
        ├── Runtime/
        ├── Shift/
        ├── Stops/
        └── Tuning/
```

### Principios de Diseño
- **Independencia del Motor (`CampusBusDriver.Core`)**: La lógica de negocio (cálculo de tiempos de parada, ledger concurrente de pasajeros, motor de reputación, máquina de estados de transmisión automática) no referencia `UnityEngine.dll`. Esto garantiza portabilidad, determinismo y ejecución de pruebas ultrarrápida.
- **Inmutabilidad y DTOs**: La transferencia de datos entre el dominio y la capa de presentación se realiza mediante estructuras de datos de solo lectura.
- **Eventos Reactivos y Concurrencia Segura**: Notificaciones de subida/bajada de viajeros, cálculo diferencial de pasajeros y registro de incidentes thread-safe (`ReaderWriterLockSlim`).

---

## 3. Controles del Vehículo

El mapeo de controles utiliza el Unity Input System (`InputSystem_Actions.inputactions`):

| Acción | Dispositivo / Teclas Primarias | Descripción |
| :--- | :--- | :--- |
| **Acelerador** | `W` / `Flecha Arriba` | Aplica torque motriz a las ruedas de tracción según marcha activa |
| **Freno de Servicio / Marcha Atrás** | `S` / `Flecha Abajo` | Aplica par de frenado neumático proporcional o marcha atrás en parado |
| **Dirección** | `A` / `D` o `Flechas Izq / Der` | Control de ángulo de giro en ruedas directrices con desmultiplicación progresiva |
| **Retardador Hidráulico (+)** | `E` | Incrementa el nivel del retardador (0 a 3) para desaceleración auxiliar continua |
| **Retardador Hidráulico (-)** | `Q` | Reduce el nivel del retardador |
| **Puertas Neumáticas** | `Espacio` | Abre o cierra puertas en parada autorizada (< 0.1 m/s) |
| **Freno de Estacionamiento** | `P` | Bloquea o libera el freno de mano mecánico |
| **Cambio de Cámara** | `C` | Alterna entre vista de cabina (primer plano) y vista de seguimiento exterior |

---

## 4. Pruebas Unitarias (EditMode)

El repositorio incluye una batería exhaustiva de más de 200 tests unitarios en `Assets/Tests/EditMode/`, cubriendo:
- Máquina de estados y curva de par de la transmisión automática (`AutomaticTransmissionTests`).
- Retardador hidráulico y disipación de frenado.
- Contabilidad de pasajeros y consistencia concurrente (`PassengerLedgerTests`).
- Evaluación de posicionamiento en dársena y penalizaciones (`StopEvaluationServiceTests`).
- Motor de reputación e impacto de confort/puntualidad (`ReputationEngineTests`).
- Control de turnos y sincronización horaria (`ShiftClockTests`).

### Ejecución de Tests
1. **Vía Unity Editor**:
   - Abrir el menú `Window` > `General` > `Test Runner`.
   - Seleccionar la pestaña **EditMode**.
   - Pulsar `Run All`.
2. **Vía LiveTestRunner**:
   - Mediante la utilidad estática `CampusBusDriver.Editor.Tooling.LiveTestRunner.RunEditMode("")` integrada para pipelines de integración continua.

---

## 5. Metodología Gitflow

El repositorio sigue un modelo estricto de ramas y convención de commits:

- **`main`**: Rama protegida de releases estables. No admite commits directos automatizados.
- **`develop`**: Rama troncal de integración continua donde convergen las características validadas.
- **Ramas de soporte**:
  - `feature/<nombre>`: Desarrollo de nuevas capacidades.
  - `fix/<nombre>`: Corrección de incidencias.
  - `docs/<nombre>`: Documentación técnica.
- **Fusiones**: Siempre mediante `git merge --no-ff` para preservar la topología de la historia.
- **Conventional Commits**: Formato obligatorio `<tipo>(<ámbito>): <descripción técnica concisa en imperativo> [(<ID_REQUISITO>)]`.
