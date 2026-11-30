# UI Style Guide — CampusBusDriver (Cáceres)

Guía visual oficial para toda la interfaz y elementos diegéticos de **CampusBusDriver**. Ninguna pantalla ni componente debe definir colores, fuentes, tamaños, espaciados ni curvas fuera de `CampusUiThemeAsset` (`Assets/UI/Theme/CampusUiTheme.asset`).

---

## 1. Dirección de Arte e Inspiración

El estilo visual abandona el aspecto de panel web genérico para apoyarse en la arquitectura y señalética municipal de **Cáceres**:

- **Piedra granítica y pizarra cálida**: superficies principales oscuras, sobrias y sólidas, sin azules corporativos fríos.
- **Papel / cal / piedra clara de parte de turno**: contraste cálido para horarios, boletines diarios y resúmenes impresos.
- **Verde autobús municipal**: color identificativo del servicio urbano y acciones positivas principales.
- **Ámbar señalización y matriz LED**: indicador exclusivo de luminosos de parada, telemetría destacada y sellos/acentos cálidos.
- **Alerta única (rojo coral)**: reservado estrictamente a peligro, error, borrado o abandono de turno.

---

## 2. Paleta de Color (Tokens Únicos)

| Rol | Token | Hex | Uso |
| :--- | :--- | :---: | :--- |
| **Granito base** | `SurfaceBase` | `#1C1A18` | Fondo de paneles principales y contenedores |
| **Granito elevado** | `SurfaceElevated` | `#272420` | Tarjetas secundarias, filas y slots |
| **Borde granítico** | `BorderGranite` | `#464038` | Marcos de paneles y divisores |
| **Papel cálido** | `PaperSurface` | `#EDE6D6` | Fichas diegéticas, carnés, cuadrantes y tickets |
| **Papel borde** | `PaperBorder` | `#C7BBA2` | Borde y trazos de parte de turno |
| **Tinta sobre papel** | `InkDark` | `#201D19` | Texto principal sobre superficies de papel |
| **Tinta atenuada papel** | `InkMuted` | `#5F574C` | Subtítulos y fechas secundarias en papel |
| **Verde autobús** | `BusGreen` | `#236B43` | Acción principal (Comenzar, Confirmar, Servicio activo) |
| **Verde autobús claro** | `BusGreenSoft` | `#4E9A6E` | Acento positivo y completados |
| **Ámbar LED / señal** | `SignalAmber` | `#F5A623` | Letrero LED `Doto`, marcas de hoy y focos activos |
| **Fondo carcasa LED** | `LedHousingDark` | `#12110F` | Marco interior de pantallas LED |
| **Ocre Cáceres** | `OchreAccent` | `#C88A36` | Acentos secundarios, insignias y sellos cálidos |
| **Alerta única** | `AlertRed` | `#C93B3B` | Único color de error, borrado, peligro o abandono |
| **Texto sobre oscuro** | `TextOnDark` | `#F4EFE6` | Texto principal sobre superficies graníticas |
| **Texto secundario oscuro** | `TextMutedOnDark` | `#B5ABA0` | Etiquetas de apoyo y metadatos sobre oscuro |
| **Descanso / bloqueado** | `OffDutyGrey` | `#6E675F` | Fines de semana y horarios bloqueados |

---

## 3. Tipografía y Jerarquía (1080p)

- **Tamaño mínimo absoluto**: **`18 px`** a resolución de referencia `1920×1080`. Prohibido bajar de `18 px` en textos legibles.
- **Familias obligatorias (`TMP_FontAsset` SDF con soporte completo `á é í ó ú Á É Í Ó Ú ü Ü ñ Ñ ¿ ¡ €`)**:
  1. **Títulos y Etiquetas**: `BarlowCondensed-Bold` (`Title` `34 px`, `SectionHeader` `24 px`) y `BarlowCondensed-SemiBold` (`Label` `20 px`).
  2. **Lectura y Datos generales**: `Barlow-Regular` (`Body` `18 px`) y `Barlow-Medium` (`Data` `22 px`).
  3. **Cartel LED de próxima parada únicamente**: `Doto_Rounded-Bold` (`Led` `24 px`). Prohibido usar `Doto` fuera de displays LED.

---

## 4. Iconografía

- **Única fuente de iconos**: Phosphor Bold (`256×256` RGBA blanco sobre fondo transparente, sin sufijo `-bold`, **26 sprites** en total incluyendo `paint-brush.png`) en `Assets/UI/Icons/` y `Assets/UI/Icons/Events/`.
- Los iconos se tiñen exclusivamente desde los tokens del tema mediante `ThemedIcon`.
- **Prohibido** añadir emojis o símbolos Unicode (`★`, `€` como icono, `✓`, `!`, `⚙`, etc.) en lugar de sprites del set.

---

## 5. Superficies, Botones y Displays (Paso 0)

- **Superficies y tarjetas**: esquinas firmes (`panelCornerRadius = 4 px`, `cardSkin = 3 px`, `paperSkin = 2 px`), borde sólido de `2 px` (`BorderGranite` / `PaperBorder`), textura de grano mineral visible también en paneles oscuros (`Tex_Panel_9Slice`, `Tex_Card_9Slice`) y sombra dura desplazada (`HardShadowColor`, `HardShadowOffset = (4, -4)`).
- **Roles de botón (`buttonCornerRadius = 2 px`)**:
  - `Primary`: relleno sólido en `BusGreen` con borde desactivado.
  - `Secondary`: solo contorno de `2 px` en `BorderGranite` sobre fondo casi transparente con realce suave en hover/pulsado.
  - `Danger`: icono sin caja rellena ni borde; en reposo usa `TextOnDark` y pasa a `AlertRed` en hover/pulsado.
  - `Neutral`: relleno `ButtonNeutral` con borde sutil en `BorderGranite`.
- **Display LED (`LedDotMatrixDisplay`)**: carcasa `LedHousingDark`, texto siempre en mayúsculas (`es-ES`), rejilla de puntos LED tileable (`Tex_LedDotMatrix`) y brillo ámbar (`GLOW_ON` en `Doto_Rounded-Bold SDF`).

---

## 6. Diegesis y Composición

- Cada pantalla debe incluir **al menos un elemento diegético**:
  - Perfiles: carné de conductor en papel con foto/silueta, número de licencia y sello.
  - Garaje / Hub: ficha de parte de servicio en papel (`PaperCardWidget`).
  - Calendario semanal y anual: cuadrante de turnos en papel, día actual rodeado a mano y eventos como sellos circulares con iconos de `Events/`.
  - Conducción: velocímetro radial de arco único (`Tex_Speedo_Dial` + `Tex_Speedo_ArcMask`), ficha de parte de turno para la hora (`PaperCardWidget`) y cartel luminoso LED ámbar (`LedDotMatrixDisplay`).
  - Pausa y resumen de jornada: ticket / parte de turno impreso en papel.
- Ningún texto ni icono se pega al borde: padding mínimo estándar `16–24 px` y separación uniforme `12–16 px` entre bloques.

---

## 7. Interactividad y Movimiento

- Todo control interactivo (`ThemedButton`) implementa obligatoriamente estado normal, **hover** (escala y realce cromático), **pulsado** y deshabilitado, más punto de enganche de sonido, leyendo duraciones y `AnimationCurve` desde `CampusUiThemeAsset`.

---

## 8. Prohibiciones Estrictas

- **Prohibido** usar emojis o símbolos Unicode decorativos como sustitutos de iconos.
- **Prohibido** hardcodear colores (`new Color(...)` / `Color32`), tamaños de fuente por debajo de `18 px`, fuentes por defecto (`LegacyRuntime.ttf` / `Arial.ttf`) o espaciados sueltos fuera del tema.
- **Prohibido** modificar `Core/` para lógica visual o romper compatibilidad del cálculo de simulación.

---

## 9. Composición del HUD de Conducción (Fase 3 / JUG-27)

El HUD de conducción (`DrivingHudScaffoldBuilder`) deja despejado el centro de pantalla y distribuye la telemetría en **5 módulos periféricos** (`1920×1080` y `1280×720` con `ScaleWithScreenSize`, sin `TextOverflowModes.Ellipsis` y mínimo `18 px`):

1. **Superior izquierda (`Panel_StressAndHorn`)**: tarjeta granítica (`ThemedPanel`, borde `BorderGranite` y sombra dura) con porcentaje de estrés (`Estrés: X %`), barra horizontal por zonas (`StressZoneGreen`, `StressZoneYellow`, `StressZoneRed`) y estado del claxon (`Claxon [H]: LISTO` o enfriamiento en segundos).
2. **Superior centro (`Panel_NextStopLed`)**: carcasa matricial (`LedDotMatrixDisplay`, fondo `LedHousingDark`, rejilla `Tex_LedDotMatrix`), cabecera de estado (`PRÓXIMA PARADA` o `EN PARADA`) y texto en mayúsculas `es-ES` con `Doto_Rounded-Bold SDF` ámbar con glow.
3. **Superior derecha (`Panel_ShiftClock`)**: ficha diegética de papel (`PaperCardWidget` sin sello, fondo `PaperSurface`, banda superior `BusGreen` y sombra dura) con la hora actual en `BarlowCondensed-Bold` (`InkDark`) y el tiempo restante (`Restan X h YY min` / `Restan YY min`, `InkMuted`).
4. **Inferior izquierda (`Panel_PassengersAndDoors`)**: tarjeta granítica con ocupación (`Pasajeros: X / 40` y diferencial en parada `(+A / -B)`), piloto circular de estado de puertas (`BusGreenSoft` cerradas / `SignalAmber` abiertas) y texto de puertas.
5. **Inferior derecha (`Panel_ArcSpeedometer`)**: velocímetro radial de arco único de `240°` (`-120°` a `+120°` sobre la vertical, sprites `Tex_Speedo_Dial` y `Tex_Speedo_ArcMask` rellenos con `Radial360` desde `Origin360.Bottom` entre `1/6` y `5/6`), lectura digital central en `km/h` y caja enmarcada en `SignalAmber` para la marcha compacta (`R`, `N`, `1`..`5`). **Sin tacómetro ni lecturas de RPM visibles.**
- **Prompt de inicio minimalista (`Panel_StartPrompt`)**: tarjeta compacta centrada que no cubre ninguno de los 5 módulos del HUD, mostrando únicamente el título de línea (`LÍNEA CAMPUS`) y el botón primario `Comenzar Jornada` (`_dailyEventText` omitido / `null` en escena).

---

## 10. Pantallas de Menú y Flujo de Navegación (Fase 4a)

Las cuatro pantallas de menú comparten el tema `CampusUiThemeAsset`, tipografía TMP SDF con mínimo `18 px` a `1080p` y la estética de piedra, papel y señalética municipal de Cáceres.

- **Inicio (`Panel_StartScreen`)**: título hero `CAMPUS BUS / DRIVER`, subtítulo `Línea Campus · Cánovas — Campus Universitario`, cartel LED ámbar con `Doto_Rounded-Bold SDF` (`LC-01 CÁNOVAS > CAMPUS`), tarjeta de papel `PULSA PARA CONDUCIR` con icono de reproducción y línea discontinua ámbar de calzada. El autobús 3D queda a la derecha.
- **Partidas (`Panel_ProfilesScreen`)**: cabecera con atrás circular y Ajustes, lista centrada de carnés de conductor en papel (nombre, jornadas, reputación y saldo), acciones de seleccionar/borrar y tarjeta discontinua `NUEVO CONDUCTOR` con fondo transparente, input subrayado y botón `+`.
- **Garaje (`Panel_GameHub`)**: barra superior con atrás, conductor, reputación, saldo, Estadísticas, Ajustes y Salir; autobús 3D a la izquierda con elipse ámbar y pista de arrastre; información del autobús y barra `MEJORAS X/30`; semana actual con 7 celdas; tarjetas de papel `PERSONALIZAR AUTOBÚS` y `MEJORAS` en el centro; `PRÓXIMO TURNO` y `COMENZAR JORNADA` a la derecha; botón `VER AÑO COMPLETO` con borde ámbar.
- **Calendario anual (`Panel_AnnualCalendarModal`)**: título `CALENDARIO ANUAL · AÑO N`, selector de 12 meses en una fila (mes activo en papel claro), cabecera LUN..DOM, cuadrícula de **35 celdas** (5x7), tarjeta de detalle de papel a la derecha con día/mes, jornada, hora grande y evento, y leyenda inferior con los tres tonos de naturaleza.

**Navegación:** Inicio -> Partidas -> Garaje. Desde Garaje se abre Personalizar, Mejoras, Estadísticas, Ajustes y Calendario anual; el botón Atrás y `Escape` recorren el historial inverso y cierran primero el modal de confirmación de borrado.

**Confirmación de borrado:** `Modal_DeleteConfirm` con tarjeta de papel, aviso irreversible y botones Cancelar/Confirmar; Cancelar conserva el perfil y Confirmar lo elimina.

**Tarjetas de acción:** las tarjetas de papel del Garaje funcionan como botones completos, con acento lateral, sombra dura y hover derivado del tema.

**Sellos de evento diario:** los 35 `EventStampWidget` de la cuadrícula anual se colorean por naturaleza: `Adverse` -> `AlertRed`, `Neutral` -> `SignalAmber`, `Bonus` -> `BusGreenSoft`; cada sello muestra su icono Phosphor de `Events/` y su etiqueta corta, con rotación de sello discreta.

**Reglas transversales:** sin avatar ni modelo de conductor en ninguna pantalla de menú; solo el autobús 3D. Sin emojis ni glifos Unicode decorativos. Los colores, tamaños y radios salen siempre de `CampusUiThemeAsset`.

---

## 11. Pantallas de Menú sin Mockup (Fase 4b)

Las pantallas **Personalizar**, **Mejoras**, **Estadísticas**, **Ajustes**, **Pausa** y **Resumen de jornada** siguen el mismo lenguaje visual: granito, papel, verde autobús, ámbar de señal y rojo solo para peligro.

- **Personalizar, Mejoras, Estadísticas y Ajustes**: se presentan como **panel de granito a la derecha sobre el Garaje**, manteniendo el autobús 3D a la izquierda. Cabecera propia con atrás circular y título; saldo solo en Personalizar y Mejoras. Contenido en tarjetas de papel con acento verde; scroll en Personalizar y Mejoras.
- **Personalizar**: tarjetas de pinturas/accesorios con muestras de color y estados `EQUIPADO` (verde relleno), `EQUIPAR` (contorno) y precio (etiqueta oscura).
- **Mejoras**: filas de papel con icono, título, descripción, cinco pips de nivel, `NV X/5`, precio o `MÁX` en gris.
- **Estadísticas**: ocho tarjetas KPI 2×4 (progreso, jornadas, objetivos, pasajeros, ingresos, reputación con mín/máx, incidentes y abandonos).
- **Ajustes**: bloques `SONIDO` y `JUEGO`; sliders/toggles verdes; `CALIDAD GRÁFICA` se muestra como texto **WIP** (sin slider) mientras no exista configuración real de gráficos.
- **Pausa**: ticket de papel centrado sobre la escena atenuada, con `PARTE DE SERVICIO`, sello `EN PAUSA`, `REANUDAR` verde, `REINICIAR TURNO` con contorno oscuro y `ABANDONAR TURNO` con contorno rojo.
- **Resumen de jornada**: ticket de papel en dos columnas; sello `COMPLETADA` verde o `ABANDONADA` rojo; pasajeros con barra, incidentes con líneas de puntos, reputación origen→destino, estrés, zona roja, ingresos y siguiente jornada.
- **Estados y tokens**: `Adverse`→`AlertRed`, `Neutral`→`SignalAmber`, `Bonus`→`BusGreenSoft`. Todo TMP ≥18 px, sin `Ellipsis` ni avatar.