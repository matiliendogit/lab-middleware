# 11. Plan de implementación

Versión 1, 30/11/2026; actualizado el 01/12 por el cambio de D31 (front React + API). Cómo construir el middleware descrito en [10](10-documento-final.md), en hitos chicos y verificables, con Claude Code y Visual Studio. El avance de los hitos está en el historial de `develop` y en `docs/RESUMEN-CONTEXTO-PROYECTO.md`.

## 1. Cómo se trabaja

**Decisión de MATI (30/11):** todo el desarrollo (código, repositorio, commits, revisiones y pruebas) se hace en **su PC personal con Visual Studio y Claude Code**. Las pruebas locales usan mensajes que ya capturó ReceptorLis 2.1, reenviados por TCP como si los mandara el equipo, más un set sintético coherente con los PDF de ejemplo. Al final se instala en LABO-05.

Este documento es **autocontenido**: Claude Code, en la PC de MATI, lo ejecuta hito por hito.

### 1.1 Requisitos en la PC de desarrollo

| Qué | Para qué |
|---|---|
| Windows 10/11 de 64 bits | Igual que LABO-05 |
| .NET 10 SDK | Compilar y probar |
| Visual Studio con soporte para .NET 10 (verificar en el instalador qué versión lo trae) | Editar y depurar el backend |
| Node.js LTS (incluye npm) | Compilar y probar el front React. **Solo en la PC de desarrollo**: no se instala en LABO-05 |
| Visual Studio Code (opcional) | Editar el front; Visual Studio también sirve |
| Git | Repositorio local. GitHub privado es **opcional**, recomendado como copia de seguridad |
| PostgreSQL **17** (la misma versión mayor que se instalará en LABO-05), solo en `localhost`. Se descartó la 18 el 02/12: EDB solo la prueba en Windows Server 2025 y 2022, más nuevos que cualquier Windows 10; la 17 se prueba en Server 2019, el equivalente de Windows 10 (LABO-05) | Base de desarrollo y pruebas de integración |
| Claude Code | Ejecutar el plan |
| Los registros crudos de ReceptorLis (`crudo_*.bin`) | Pruebas de reenvío. Van a `datos-locales/`, fuera de git, hasta anonimizarlos |

### 1.2 Cómo arrancar

**Hecho el 02/12:** el repositorio está en `d:\Proyectos\lab-middleware` (el contenido de `repo-inicial/` pasó a la raíz), vinculado al remoto privado `https://github.com/matiliendogit/lab-middleware.git`, con las ramas `main` y `develop` (flujo en `CLAUDE.md`). `.gitattributes` marca `*.bin` y `*.pdf` como binarios para que git no toque los mocks.

**La base del repositorio no tiene el anexo A** ni el mensaje de ejemplo del §6: por decisión de MATI, esos mensajes reales anonimizados van en `datos-locales/base_anexoA_mensajes.md`. Si después cambia algún documento en el proyecto, copiarlo de nuevo, quitando otra vez ese anexo.

**`datos-locales/` no vino en `repo-inicial/`:** se rearma desde la carpeta ReceptorLis de Drive. Los registros (`crudo_*.bin`, `legible_*.txt`) y la base original con el anexo A van a `datos-locales/capturas/`; de ahí salen `bs200e/anexoA_mensaje1..4.bin` (verificados contra `crudo_20261128_172.16.0.113.bin`, que pesa 1178 bytes = 297 + 289 + 297 + 295: es la concatenación de los 4 mensajes), los ACK del anexo B y el control del 5/11. Los PDF de ejemplo del laboratorio no están en Drive: MATI los copia a `datos-locales/pdf/` antes de H7. `crudo_20261128_127.0.0.1.bin` es del simulador viejo y no se usa (R38).

Para cada hito: abrir Claude Code en la carpeta y pedir *"Leé CLAUDE.md y docs/10. Ejecutá el hito H<N> del docs/11."*, uno por vez.

Las reglas para el código están en `CLAUDE.md`, incluido el **estilo**: legible para un programador junior, comentarios justos, SOLID y clean code **con criterio**: se abstrae solo donde hay una variación real (adaptador de equipo, entrada de pedidos, reloj, acceso a datos), no por regla.

### 1.3 Datos de prueba

| Set | Qué prueba | Dónde |
|---|---|---|
| **Anexo A** (4 mensajes reales anonimizados), **anexo B** (4 ACK reales) y control del 5/11 | Marco, parser, ACK byte a byte (R38) | `datos-locales/bs200e/` (ya listo, **fuera de git**) |
| **Mocks sintéticos**: 6 escenarios con los protocolos 167541 y 167662 | Cruce de punta a punta: rutina, urgente, `DIL 1/5`, variante Wiener, `167604/5`, apellido que no coincide | `tests/mocks/bs200e/` (ya listo, **en git**; ver su README) |
| **Capturas de ReceptorLis** | Volumen y casos reales; como sus protocolos no tienen PDF, prueban "esperando protocolo" y "sin asignar" | `datos-locales/capturas/` (**fuera de git**) |
| **PDF**: mock generados por las pruebas imitando el formato real, y los 2 de ejemplo del laboratorio | Lector de protocolos | Mocks: generados en las pruebas (**en git** solo el código que los genera). Ejemplos: `datos-locales/pdf/` (**fuera de git**) |

**Por qué hace falta el set sintético:** los mensajes capturados por ReceptorLis traen otros números de protocolo, que no coinciden con los PDF de ejemplo (167662 y 167541). Con solo esos datos, el cruce nunca asignaría nada. Los sintéticos tienen la misma estructura byte a byte que el mensaje real 1 (verificado al generarlos) y los números de los PDF.

**Datos de prueba fuera del repositorio (decisión de MATI):** aunque el repositorio sea privado, no se sube ningún dato real o capturado, ni siquiera anonimizado. En git solo van los mocks sintéticos y la guía `tests/mocks/README.md`, que explica el formato y dónde poner cada archivo local. Las pruebas que usan `datos-locales/` llevan la categoría `DatosLocales` y se saltean solas si la carpeta no existe.

**Anonimización:** `Bs200eSim anonymize` (H4) reemplaza `PID-5` y `OBR-2` por textos de la misma longitud. Sirve para compartir un caso concreto (por ejemplo, con quien ayude a depurar) sin exponer pacientes. El resultado también queda en `datos-locales/anonimizados/`, fuera de git.

## 2. Estructura del repositorio (monorepo: .NET 10 + front React)

```
lab-middleware/
├─ LabMiddleware.slnx                solución (formato XML, el que crea el SDK de .NET 10)
├─ Directory.Build.props             opciones comunes de compilación (.NET 10, nulos, advertencias como error)
├─ Directory.Packages.props          versiones de los paquetes NuGet, en un solo lugar
├─ .editorconfig                     formato y nombres del código
├─ CLAUDE.md                         reglas del proyecto
├─ datos-locales/                    registros sin anonimizar (en .gitignore)
├─ docs/                             copia de 00 a 11
├─ src/
│  ├─ LabMiddleware.Domain/          núcleo: protocolo, determinación, muestra, asignación,
│  │                                 interpretación, reglas de cruce. Sin dependencias externas.
│  ├─ LabMiddleware.Application/     casos de uso y puertos (interfaces): contrato común de
│  │                                 adaptador IInstrumentAdapter (02 §3.1), IResultSink,
│  │                                 IOrderSource, acceso a datos (el reloj es TimeProvider de .NET)
│  ├─ LabMiddleware.Instruments.Bs200e/         marco MLLP, ACK, parser HL7, lector de PID-5 y
│  │                                 diario de solo agregado con escritura forzada a disco
│  ├─ LabMiddleware.Orders.Pdf/      lector de protocolos (PdfPig) y sondeo de carpeta
│  ├─ LabMiddleware.Persistence/     PostgreSQL (Npgsql + EF Core), migraciones, roles
│  └─ LabMiddleware.Host/            ASP.NET Core (API REST, SignalR si hace falta,
│                                    archivos del front en wwwroot) + servicio de Windows;
│                                    arma todo, servicios en segundo plano, appsettings
├─ web/                              front React + TypeScript (Vite) + MUI, se crea en H10
│  ├─ src/api/                       cliente HTTP y tipos generados del contrato OpenAPI
│  ├─ src/pages/                     una carpeta o archivo por pantalla de 07
│  ├─ src/components/                componentes reutilizados de verdad
│  └─ package.json                   `npm run build` deja el resultado en wwwroot del Host
├─ api/openapi.json                  contrato de la API, generado y versionado en git
├─ tools/
│  ├─ Bs200eSim/                     consola: actúa como el BS-200E (send, replay, scenario)
│  │                                 y anonimiza capturas (anonymize)
│  ├─ deploy/                        scripts PowerShell de instalación: base y roles (H5a), el resto en H13
│  └─ dev/                           scripts de la PC de desarrollo (aplicar migraciones)
└─ tests/
   ├─ mocks/                         mocks sintéticos del BS-200E y su guía (README)
   ├─ Shared/                        ayudas compartidas por los proyectos de prueba (rutas de datos,
   │                                 lector de marco, receptor de prueba); se enlazan, no se compilan aparte
   ├─ Bs200eSim.Tests/               pruebas de la herramienta (H4b)
   ├─ LabMiddleware.Domain.Tests/
   ├─ LabMiddleware.Instruments.Bs200e.Tests/
   ├─ LabMiddleware.Orders.Pdf.Tests/
   ├─ LabMiddleware.Persistence.Tests/     contra un PostgreSQL de prueba
   └─ LabMiddleware.Scenarios.Tests/       escenarios de punta a punta (08 §2.3)
```

**Dependencias permitidas:** `Domain` no depende de nada. El front (`web/`) solo conoce la API (su contrato OpenAPI); no comparte código con .NET. `Application` depende de `Domain`. Los adaptadores, `Orders.Pdf`, `Persistence` y `Reports` dependen de `Application`. Solo `Host` conoce a todos. Así se cumple que el núcleo no conozca TCP, HL7 ni PDF ([02](02-arquitectura-general.md) §1).

Se usan seis proyectos de código y no más (eran siete: `LabMiddleware.Reports`, previsto para generar la hoja con QuestPDF, se quitó en H11 porque la hoja es una vista imprimible del navegador; sus reglas están en `Domain/Protocols`): alcanza para mantener las fronteras sin construir de más (K11). **Decisión de MATI (02/12):** el contrato del adaptador vive en `Application` (es un puerto más) y el diario dentro de `Instruments.Bs200e`; cuando se sume un segundo equipo, el diario pasa a un proyecto propio para que lo compartan.

## 3. Hitos

Cada hito se puede probar **sin el equipo**. El criterio de terminado es verificable por alguien que no escribió el código.

### H0. Repositorio y esqueleto
- Solución, proyectos vacíos, `CLAUDE.md`, `docs/`, `.editorconfig`, `.gitignore`.
- `.gitignore` con `datos-locales/`, `bin/`, `obj/` y archivos de configuración local.
- Si MATI usa GitHub: repositorio **privado** y, opcionalmente, GitHub Actions en Windows.
- `.gitignore` también con `web/node_modules/`, `web/dist/` y `src/LabMiddleware.Host/wwwroot/` (el front compilado no va a git). La carpeta `web/` se crea recién en H10.
- **Terminado cuando:** `dotnet build` y `dotnet test` pasan en la PC de MATI y `git status` no muestra nada de `datos-locales/`.

### H1. Datos de prueba: mocks y datos locales
Los mocks ya están en el repositorio y `datos-locales/` se rearma desde Drive (§1.2). Este hito los verifica.
- `tests/mocks/` al repositorio; `datos-locales/` al lado, fuera de git. Un helper de pruebas (`TestPaths`, en `LabMiddleware.Instruments.Bs200e.Tests`) que ubique `datos-locales/` y saltee la prueba si no existe; si la carpeta existe y falta un archivo, la prueba falla. La semilla del mapeo del doc 09 pasó a H6 (decisión de MATI, 02/12).
- **Pruebas (DatosLocales):** tamaños 297, 289, 297 y 295 bytes de los mensajes del anexo A; los mismos separadores por segmento que los mocks; la sesión completa es la concatenación de los 4; ningún `0x0A`; los ACK del anexo B empiezan con `0x0B` y terminan con `0x1C 0x0D`. **Pruebas (mocks):** cantidad de mensajes, nada fuera de marco, ningún `0x0A`, segmentos `MSH`, `PID`, `OBR` y `OBX`, y los mismos separadores por segmento que el equipo real (20, 31, 48, 18).
- **Terminado cuando:** esas pruebas pasan en la PC de MATI, y sin `datos-locales/` (por ejemplo, en una copia del repositorio sin esa carpeta) las `DatosLocales` aparecen salteadas y el resto pasa.

### H2. Marco y ACK (funciones puras)
- Separador de mensajes por `<VT>`…`<FS><CR>` con búfer por conexión (R5). Constructor de ACK (R9, R13).
- **Pruebas:** mensaje partido en 1, 2 y N bytes; 4 mensajes pegados; bytes fuera de marco; marco sin cierre; ACK byte a byte igual al anexo B salvo `MSH-7`.
- **Terminado cuando:** pasan todas las pruebas de 08 §2.1 que tocan marco y ACK.

### H3. Parser HL7 y lectura de `PID-5`
- Campos por número, Latin-1, `MSH-16` primero, paciente contra control (R6, R7, R14). Valor como texto y decimal (R23, R24); un valor no numérico (`>`, `<`, texto) queda como texto y va a revisión. `OBX-7`, `OBX-8` y `OBX-11` se guardan siempre, aunque vengan vacíos (P-D9, P-D2). Horas y desfase (R28).
- Lector de `PID-5`: protocolo, varios protocolos, `DIL 1/N`, texto extra, casos ambiguos ([04](04-adaptador-bs200e.md) §4.1).
- **Dónde quedó (02/12):** el parser en `LabMiddleware.Instruments.Bs200e/Parsing`; el lector de `PID-5` en `LabMiddleware.Domain/Samples` (decisión de MATI: es una convención del laboratorio). Se corrigieron las horas imposibles de `MSH-7` de los mocks 01 y 02, y una prueba sintética verifica que una hora inválida va a revisión sin romper nada.
- **Pruebas:** los 4 mensajes campo por campo contra la tabla de la base §6; cultura `es-AR`; todos los ejemplos de `PID-5` de 04 §4.1 y 08 §2.3 (17 a 19).
- **Terminado cuando:** las pruebas pasan con cultura invariante y `es-AR`.

### H4. Receptor TCP, diario y herramienta `Bs200eSim`
Se divide en dos partes (02/12), cada una con su rama y su merge:

**H4a. Receptor y diario.** Servidor TCP con puerto y lista de IP configurables (R1 a R3). Diario con escritura forzada antes del ACK (R8, R12), en JSON Lines (decisión de MATI; formato en doc 04 §2.2). Registro de conexiones con `ILogger` (la tabla `conexion` llega en H5). El reloj es `TimeProvider` de .NET (decisión de MATI). El Host lo arranca como servicio en segundo plano con la sección `Bs200e` de appsettings.
- **Pruebas H4a:** receptor real en un puerto libre: 12 ACK en orden para el mock 01 y el diario con exactamente esos bytes; mensaje byte por byte; basura antes del marco; `ADT^A01` sin ACK; IP no autorizada cerrada sin guardar nada; conexión sin tráfico que sigue abierta; diario que falla sin ACK; conexión nueva que reemplaza a la vieja; marco sin cerrar guardado como pedazo. **DatosLocales:** los 4 mensajes del anexo A reciben ACK idénticos al anexo B.
- **Terminado cuando:** pasan esas pruebas y el Host, con la configuración del repositorio, recibe y confirma un mock por TCP.

**H4b. `Bs200eSim`.** Herramienta de consola `tools/Bs200eSim`, que se conecta como el equipo:

| Comando | Qué hace |
|---|---|
| `send <archivo.bin>` | Manda los mensajes de un fixture y espera cada ACK (hasta 5 s, como "Lím tiem espe respu" del equipo) |
| `replay <crudo.bin>` | Lee un registro crudo de ReceptorLis, **separa los mensajes por el marco** (ignora bytes fuera de marco) y los reenvía uno por uno esperando el ACK. Informa cuántos envió, latencias y ACK recibidos |
| `scenario <nombre>` | Manda un mock de `tests/mocks/bs200e/` |
| `anonymize <entrada> <salida>` | Reemplaza `PID-5` y `OBR-2` de cada mensaje por un texto de la misma longitud (`900001` + relleno) y guarda el resultado. No toca nada más |

  Opciones comunes: `--host`, `--port`, `--split N` (partir cada mensaje en lecturas de N bytes), `--concat` (pegar mensajes), `--delay ms`, `--no-ack-wait`, `--drop-after N` (cortar la conexión).

- **[Hecho] formato de `crudo_*.bin` (verificado el 02/12):** es la concatenación de lo recibido, con el marco y sin encabezados propios de ReceptorLis. `crudo_20261128_172.16.0.113.bin` pesa 1178 bytes = 297 + 289 + 297 + 295, sin bytes fuera de marco, y cada mensaje coincide campo por campo con el anexo A salvo `PID-5` y `OBR-2` (§1.2). `replay` igual separa por el marco e ignora lo que esté afuera.
- **Pruebas H4b** (proyecto `tests/Bs200eSim.Tests`): `anonymize` mantiene el tamaño de cada mensaje y la cantidad de separadores, y solo cambia `PID-5` y `OBR-2`; lectura de opciones; `send` del mock 01 contra un receptor real recibe 12 ACK, también con `--split` y `--concat`; `--drop-after`; `replay` de `anexoA_sesion_completa.bin` manda 4 mensajes.
- **Terminado cuando (todo H4):** con la herramienta en la misma PC, el ACK sale en menos de 40 ms (referencia de la base), los bytes del diario son idénticos a los fixtures, y un `crudo_*.bin` real de ReceptorLis se reenvía completo.
- **Resultado (02/12, PC de desarrollo):** los 4 mensajes del anexo A llegan al diario idénticos a los archivos; los 3 `crudo_*.bin` reales (4, 1 y 1 mensajes) se reenvían completos y con ACK. ACK entre 2,6 y 7,7 ms, **salvo el primer mensaje después de arrancar el servicio: 57 a 76 ms**, por la compilación JIT y la primera apertura del diario. Es un costo de una sola vez por arranque (el equipo espera 5 s); si hiciera falta, se puede "precalentar" el receptor al arrancar.
- `Bs200eSim` cierra la conexión en orden (avisa el fin y lee lo que falte): si se cierra con ACK sin leer, Windows corta con un reset y el receptor puede perder mensajes que todavía no procesó. Solo `--drop-after` corta de golpe, a propósito.

### H5. Base de datos e ingesta
Se divide en dos partes (03/12), cada una con su rama y su merge. **Decisiones de MATI (03/12):** EF Core con Npgsql; migraciones en un paso aparte, con el rol dueño; solo la capa inmutable; el ACK se guarda en la misma línea del diario que el mensaje.

**H5a. Base y guardado.** Script de base y roles (`tools/deploy/New-LabDatabase.ps1` con `create-database.sql`). Esquema de la capa inmutable de [03](03-modelo-de-datos.md) con migraciones (§7 de ese documento). Roles: aplicación sin `UPDATE`/`DELETE` sobre tablas inmutables; purga con otro rol. El puerto `IReceivedMessageStore` (`Application/Ingestion`) y su implementación `ReceivedMessageStore` (`Persistence`), idempotente por equipo, archivo y posición.
- **Pruebas H5a** (`tests/LabMiddleware.Persistence.Tests`, categoría `BaseDeDatos`): lo guardado se lee igual (bytes, `015`, `0,85` exacto con es-AR, el instante de llegada); guardar dos veces la misma posición deja una fila; el control va a su tabla (R15); el pedazo se guarda sin resultados; conexiones (cierre, "sin cierre registrado", repetir eventos); el rol de aplicación no puede editar, borrar ni cambiar el esquema, y el de purga sí puede borrar.
- **Resultado (03/12):** 38 pruebas nuevas en verde; migración aplicada a la base de desarrollo con `tools/dev/Update-DevDatabase.ps1`.

**H5b. Ingesta desde el diario.** Cola interna diario → núcleo; idempotencia por archivo y posición; recuperación al arrancar. La cola es el diario mismo, leído cada 1 s (doc 02 §4); el ACK y los eventos de conexión van en el diario (doc 04 §1 y §2.2).
- **Pruebas:** cortar el proceso entre el ACK y la base, reiniciar y verificar que el mensaje se procesa una sola vez; base detenida durante la recepción, los ACK siguen saliendo (08 §2.2). En `tests/LabMiddleware.Scenarios.Tests` (`DurabilityTests`, con su propia base `lab_middleware_test_scenarios`) más pruebas de la ingesta, el conversor y el diario sin base en `LabMiddleware.Instruments.Bs200e.Tests`.
- **Terminado cuando (todo H5):** pasan las pruebas de durabilidad de 08 §2.2.
- **Resultado (03/12, PC de desarrollo):**
  - 334 pruebas en verde, estables en 3 corridas; sin `database.local.json` las de base se saltean.
  - **De punta a punta con el Host:** los 4 mensajes del anexo A recibieron ACK y quedaron en la base con bytes idénticos a los archivos, con su ACK y la conexión cerrada como "cierre remoto".
  - **Corte con la base caída:** con la base inalcanzable, el mock 01 recibió 12 ACK (2,9 a 4,6 ms salvo el primero) y no se guardó nada. Después se cortó el Host con `Stop-Process -Force`; al arrancarlo de nuevo quedaron los 12 mensajes, una sola vez, y siguieron siendo 12 después de otro reinicio. La base se hizo inalcanzable apuntando el Host a un puerto sin servidor, porque detener el servicio de PostgreSQL pide permiso de administrador.
  - **`replay` de los 3 `crudo_*.bin` reales:** los 6 mensajes quedaron guardados (5 resultados y el control del 5/11).
  - **Pendiente para H13:** con la base caída, EF Core registra su propio error en cada reintento (cada 5 s), además del aviso único de la ingesta. Se ajusta al configurar el registro en archivos.

### H6. Catálogo y mapeo
- Semilla del mapeo del doc 09 en git (son códigos de configuración, no datos de pacientes), en el formato que se decida al diseñar la tabla. Códigos como texto exacto (`015`, `022`).
- Carga inicial desde esa semilla (46 pruebas, variantes, tipo, verificado o no) y del catálogo de prácticas con el hepatograma.
- **Terminado cuando:** cada código del doc 09 resuelve a su determinación o a "sin verificar", y un código desconocido no falla.
- **Decisiones de MATI (03/12):**
  - semilla en JSON (`src/LabMiddleware.Persistence/Seed/bs200e-catalog.json`), que carga la migración `AddTestCatalog`;
  - todas las variantes activas;
  - solo datos de identificación: unidades, decimales y redondeo llegan en H10.
- **Resultado (03/12):**
  - En el dominio, `TestCatalog.Resolve` (`Domain/Catalog`) da la prueba mapeada por texto exacto, o "sin mapeo" con una sugerencia si un código mapeado difiere solo en ceros a la izquierda. En persistencia, `TestCatalogReader` arma ese catálogo desde la base.
  - 77 pruebas nuevas: las 46 filas del doc 09 contra la semilla, los tipos de prueba, la validación de la semilla, la lectura desde la base y los permisos. `lab_app` solo puede leer el catálogo.
  - En la base de desarrollo quedaron 46 pruebas (21 verificadas), 38 prácticas y 8 ítems.
  - El doc 10 decía 18 pruebas sin verificar; son 25.

### H7. Lector de protocolos PDF
Se divide en dos partes (03/12), cada una con su rama y su merge.
- **H7a. Lector:** lectura por rótulos, validación estricta y rechazo con motivo, sin carpeta ni base (`Orders.Pdf/Reading`; doc 05 §4).
  - **Resultado (03/12):** 29 pruebas en verde con PDF mock y los 2 de ejemplo (`DatosLocales`).
  - Dos nombres del catálogo se corrigieron con lo impreso: 1070 y 168.
- **H7b. Sondeo y guardado:** carpeta, estabilidad, copia local, hash, tabla `pdf_document` y servicio en el Host (doc 05 §3).
  - **Resultado (03/12):**
    - 457 pruebas en verde en dos corridas. Son nuevas:
      - 10 del sondeo, con carpetas temporales: nuevo, renombrado, a medio copiar, abierto para escritura, viejo, dos impresiones, roto, sin carpeta y base caída;
      - 6 de persistencia y de permisos;
      - 1 escenario con base real: una copia renombrada y un reinicio siguen dando 2 documentos.
    - **De punta a punta con el Host:**
      - los 2 PDF de ejemplo quedaron aceptados (167541 y 167662) con sus copias;
      - una copia renombrada no agregó nada;
      - un archivo que no es PDF quedó rechazado (`Unreadable`).
- **Decisiones de MATI (03/12):**
  - copia en una carpeta local;
  - se guardan paciente, edad, médico y obra social, nunca el DNI ni el saldo;
  - solo se leen los PDF de las últimas 48 h, configurable;
  - los mocks copian los 2 ejemplos, que son ficticios.
- Sondeo de carpeta, estabilidad, copia local, hash, lectura por rótulos, validación estricta, rechazo con motivo ([05](05-entrada-de-protocolos-pdf.md)).
- **Pruebas:** PDF **mock** generados en la prueba imitando el formato de 05 §2 (167541 y 167662) dan exactamente los campos y estudios esperados; otro mock con el nombre del paciente más largo (columna derecha corrida); archivo a medio copiar; mismo protocolo impreso dos veces. **DatosLocales:** los 2 PDF de ejemplo del laboratorio dan lo mismo que sus mocks.
- **Terminado cuando:** pasan esas pruebas y la idempotencia funciona con una carpeta local que simula la compartida.

### H8. Cruce y asignación
Se divide en tres partes (03/12), cada una con su rama y su merge (decisiones de MATI en el doc 06 §0):
- **H8a. Protocolos virtuales:** del PDF aceptado al protocolo con sus determinaciones (paneles por catálogo, otro equipo, práctica desconocida); reimpresiones; PDF rechazados a revisión.
  - **Resultado (03/12):** 479 pruebas en verde, 19 de ellas nuevas:
    - 7 del expansor de protocolos;
    - 8 de escenario contra la base, entre ellas que 167541 da 15 determinaciones (12 que hace el equipo) y que 167662 tiene el cloro como de otro equipo;
    - 1 del lector del catálogo;
    - 3 de permisos de las tablas nuevas.
- **H8b. Muestras y asignación automática** (doc 06 §0).
  - **Resultado (03/12):** 517 pruebas en verde. Son nuevas:
    - 19 de las reglas del cruce y de las muestras, en `Domain.Tests`;
    - 19 de escenario contra la base, con el camino real completo (`PipelineTestHost`: receptor, ingesta, sondeo de PDF y cruce). Cubren los escenarios 1, 2, 4, 5, 6, 7, 12, 16, 17 (con la reevaluación al llegar el segundo PDF), 18 y 19, la dilución automática (D33), la espera de 2 h y el mensaje no interpretable;
    - el `replay` de las 3 capturas reales con los 2 PDF de ejemplo: cero asignaciones.
  - **Ayudas de prueba:** `MessageEditor` y `BaseDocumentMessages` pasaron a `tests/Shared`.
- **H8c. Sugerencias, apellido que no coincide y calculadas (LDL, calcio corregido).**
  - **Resultado (03/12):** 571 pruebas en verde. Son nuevas:
    - 45 de reglas puras en `Domain.Tests`: números parecidos, apellido, criterios de las calculadas (con los límites 150, 70 y 120, las unidades y la falta de la TG o la albúmina), orden de las sugerencias y las ramas nuevas del cruce;
    - 8 de escenario contra la base: 3 (sugerencia), 4 (apellido, mock 06), 13 (TG 180 y después la LDL directa, preseleccionada), 15 (albúmina 4,2) y 20 (TG 150 y LDL 70), más la LDL calculada dentro del criterio.
  - Sin migración: los tipos de caso nuevos y las sugerencias van en `review_case` (doc 03).
- **Los escenarios 9, 10, 11 y 14 pasan a H9** (necesitan ediciones); el 21 a H12.
- Agrupación, asignación solo exacta y única (D30), esperando protocolo, sin asignar con sugerencias, varios protocolos, dilución propuesta, duplicados, variantes, calculadas y LDL ([06](06-cruce-y-asignacion.md)).
- **Pruebas:** los escenarios 1 a 20 de 08 §2.3, combinando los mocks del BS-200E y los PDF mock, en los dos órdenes de llegada (PDF antes y después de los mensajes). Además, `replay` de una captura de ReceptorLis (`datos-locales/`, prueba manual): todo debe quedar en "esperando protocolo" o "sin asignar", nada asignado por error.
- **Dilución automática (D33):** prueba con un mock sintético que manda dos resultados de la misma prueba y la misma muestra (simula una dilución automática del equipo): ambos se guardan, va a revisión sin preseleccionar y la hoja lo muestra pendiente; si después llega `DIL 1/N` de esa muestra, se preselecciona la manual. Cuando H14 muestre los bytes reales, se reemplaza el mock por uno basado en ellos.
- **Terminado cuando:** pasan los 20 escenarios y la prueba de dilución automática.

### H9. Interpretación, ediciones y auditoría
Se divide en dos partes (03/12), cada una con su rama y su merge (decisiones de MATI en el doc 06 §0):
- **H9a. Valores, revisión, auditoría y concurrencia** (escenarios 9, 11 y 14).
  - **Resultado (03/12):** 642 pruebas en verde. Son nuevas:
    - 46 de reglas puras en `Domain.Tests`: factor, número tipeado con `es-AR`, estado de cada versión, valor mostrado y marca, estado de la determinación y operandos;
    - 6 de permisos: `lab_app` no puede modificar ni borrar las versiones ni la auditoría;
    - 19 de escenario contra la base: 9 (factor a la muestra `DIL 1/5`), volver al original, 11 (versión vieja, dos puestos a la vez y elección con una versión vieja), 14 (factor a la BT con la BI recibida), elegir la diluida o la pura, confirmar una dilución, aceptar el criterio de la LDL, ediciones rechazadas, auditoría, y que ninguna edición cambia la capa inmutable (hash de `raw_message` y `received_result`).
  - Sin pantallas ni API: las acciones (`ResultValueEditor`, `ReviewActions`) las expone H10.
- **H9b. Asignación a mano, descartes y protocolos** (escenario 10).
  - **Resultado (03/12):** 663 pruebas en verde. Son nuevas:
    - 5 de `CrossRules.EvaluateManual` en `Domain.Tests`;
    - 16 de escenario contra la base:
      - 10, con un protocolo manual con el número errado que se corrige, y con un protocolo de PDF renombrado (se deshacen las automáticas y queda la manual);
      - asignar desde la sugerencia, con apellido que no coincide o con varios protocolos;
      - prueba no pedida rechazada;
      - asignar la muestra entera;
      - desasignar, reasignar y descartar, que no se vuelven a cruzar;
      - protocolo manual con número repetido;
      - PDF de un protocolo manual;
      - conflicto al editar un protocolo;
      - auditoría.
  - Migración `AddManualAssignment`: `original_number`, `origin` y `number_set_at` en `protocol`.
- Versiones de valor, factor de dilución, motivos, marca, historial, operador opcional, control de concurrencia entre puestos.
- **Pruebas:** factor sobre varios resultados; volver atrás; dos ediciones simultáneas (la segunda recibe aviso); calculada a revisión al editar un operando.
- **Terminado cuando:** ninguna edición toca la capa inmutable (verificado con los permisos de la base).

### H10. API y web interna (front React)
Se hace en dos partes, en este orden: primero la API (se prueba sola, sin front) y después el front. Los componentes son **MUI** con el tema de [07](07-interfaz-y-salida.md) §1.1 (D32). Al empezar el hito, MATI confirma si hace falta SignalR.

**División (03/12, decisiones de MATI en doc 07 §1):**
- **H10a:** la API completa, sin front;
- **H10b:** front base, protocolos con su detalle y la bandeja;
- **H10c:** muestras, controles, configuración y protocolos a mano.

**Tiempo real:** consulta cada 5 s, sin SignalR.

- **Cierre de H10 (03/12):** `dotnet publish` del Host (`-c Release -r win-x64 --self-contained`) incluye el front compilado en `wwwroot`, sin cambios en el `.csproj`. Lo único que falta es la prueba manual guiada de MATI (dos navegadores). La columna "Impreso" de la lista y la acción "Imprimir" del detalle (07 §2.2) pasan a H11, porque dependen de la hoja.

- **H10c. Resultado (03/12):** las pantallas que faltaban, sin cambios en la API.
  - **Muestras** (07 §2.4): por `OBR-3`, con `PID-5`, urgente, tipo, horas y cada resultado con el valor del equipo y su protocolo. Solo lectura; asignar la muestra sigue en la bandeja.
  - **Controles** (07 §2.5): tabla de solo lectura.
  - **Configuración** (07 §2.6): en el mapeo se editan activa y decimales (0 a 6 o "como llega"), con confirmación explícita porque afecta a todas las hojas. Equipo, carpeta de PDF y espera se muestran, pero se cambian en appsettings (D29).
  - **Protocolos a mano:** un diálogo para crear (número, fecha, paciente y prácticas del catálogo) desde la lista y desde la bandeja, y para editar número y paciente desde el detalle. Las reglas (número único, solo dígitos) las valida el backend y el error se muestra en el diálogo.
  - **Diferencias con 07 §2.6:** motivos de edición y retención no se editan desde la web: los motivos son fijos en el código (`EditReason`) y la retención llega en H12.
  - **Verificación:** `npm run lint`, `npm run test` (9 pruebas) y `npm run build` sin errores; `dotnet test` en verde. En el navegador, con el Host real: configuración y su confirmación, el alta con un número inválido (el error del backend aparece en el diálogo) y muestras vacías. Queda la prueba manual guiada de MATI (dos navegadores, simulador, `dotnet publish`).
  - **Nota:** en Windows, Vitest falla si se corre desde una ruta con la unidad en minúscula (`/d/...` de Git Bash); desde `D:\` funciona.

- **H10b. Resultado (03/12):** front en `web/`.
  - **Base:** plantilla actual de Vite (React 19, oxlint en lugar de ESLint, sin Prettier), MUI 9 con el tema de 07 §1.1, Roboto local (`@fontsource/roboto`, la LAN no tiene internet), React Router 8 y TanStack Query.
  - **TypeScript 5.9:** `openapi-typescript` todavía no soporta la 7.
  - **Pantallas:**
    - protocolos, con filtros, búsqueda, avance y estado;
    - detalle, con factor a varios, corregir, dudoso, volver al original, desasignar, elegir en un duplicado, confirmar dilución, aceptar avisos y el historial;
    - bandeja, con sin asignar, revisión y esperando: asignar un resultado o la muestra con el protocolo sugerido, confirmar, aceptar y descartar.
  - **Barra de estado** en todas las pantallas.
  - **El Host sirve `wwwroot`**, con *fallback* a `index.html`.
  - **Verificación:** `npm run lint`, `npm run test` (8 pruebas de Vitest) y `npm run build` sin errores. Con el Host real, los 2 PDF de ejemplo y los mocks, se probaron en el navegador la lista, el detalle, la elección de la urea diluida (×5 con marca y aviso) y la asignación desde la bandeja.

- **H10a. Resultado (03/12):** 704 pruebas en verde. Son nuevas:
  - 19 de dominio: `ValueFormatter`, `ReviewTabs` y avance del protocolo;
  - 2 de permisos del mapeo;
  - 20 de la API contra el Host real (`ApiTestHost`, en `Scenarios.Tests`, que usa su misma base): cada endpoint, el `409`, el `400`, los valores con `es-AR` y con cultura invariante, el puesto en la auditoría y el contrato.
  - **Endpoints:** *minimal APIs* en `src/LabMiddleware.Host/Api/`, un archivo por pantalla.
  - **Contrato:** `api/openapi.json`. Lo actualiza una prueba: si la API cambia, la prueba reescribe el archivo y falla, para que el cambio se vea en el commit. Los enums se listan por nombre y los números son solo números.
  - **Diferencias con el cuadro de abajo:**
    - "esperando" es `GET /api/waiting-results`;
    - la configuración es `GET /api/config` y `PUT /api/config/mapping/{testCode}`;
    - SignalR no se hace;
    - en desarrollo, el Host usa `launchSettings.json` (`localhost:5109`); en LABO-05, `Urls` va en `appsettings.Production.json` (H13).

**10a. API REST** (en `LabMiddleware.Host`, controladores o *minimal APIs*, lo que resulte más legible):

| Pantalla de [07](07-interfaz-y-salida.md) | Endpoints (orientativos) |
|---|---|
| Estado (§2.1) | `GET /api/estado` |
| Protocolos y detalle (§2.2) | `GET /api/protocolos?filtro=`, `GET /api/protocolos/{numero}` |
| Acciones sobre resultados (§2.2) | `POST /api/resultados/{id}/factor`, `/correccion`, `/dudoso`, `/elegir`, `/desasignar`; `GET /api/resultados/{id}/historial` |
| Sin asignar y revisión (§2.3) | `GET /api/bandeja?tipo=sin-asignar\|revision\|esperando`, `POST /api/bandeja/{id}/asignar`, `/unir`, `/descartar` |
| Muestras del equipo (§2.4) | `GET /api/muestras` |
| Controles (§2.5) | `GET /api/controles` |
| Configuración (§2.6) | `GET`/`PUT /api/config/mapeo`, `/equipo`, `/carpeta-pdf`, `/motivos`, `/retencion` |
| Hoja (H11) | `GET /api/protocolos/{numero}/hoja.pdf` (se completa en H11) |

- Objetos de transferencia (DTO) propios de la API, separados de las entidades del dominio. Valores de resultados como **texto** ya formateado con coma (D21), nunca como número JSON (K28).
- Contrato **OpenAPI** generado por ASP.NET Core y guardado en `api/openapi.json`; si cambia, el cambio se ve en el commit.
- Conflicto de edición entre puestos (H9): la acción manda la versión que vio el operador; si cambió, la API responde `409` con el valor nuevo.
- Tiempo real: si se confirma, un *hub* de SignalR que solo avisa "cambió X" (protocolo, bandeja, estado); el front vuelve a pedir a la API. Si no, consulta cada pocos segundos.
- **Pruebas de la API:** pruebas de integración con `WebApplicationFactory` contra el PostgreSQL de prueba: cada endpoint del cuadro, un `409` por edición simultánea, un valor `0,85` que sale como texto igual con cultura `es-AR` e invariante.

**10b. Front React** (carpeta `web/`):
- Vite + React + TypeScript (`strict`). **MUI** (`@mui/material`, `@mui/icons-material`) con el tema de 07 §1.1 copiado en `web/src/theme.ts` y aplicado con `ThemeProvider` y `CssBaseline` (D32). Para las tablas grandes, el `Table` de MUI; `DataGrid` solo si hace falta ordenar y filtrar mucho, y en su versión gratuita. Ruteo con React Router; una página por pantalla de 07. Datos del servidor con una sola herramienta (sugerida: TanStack Query, que también simplifica volver a pedir datos después de un aviso). Sin gestor de estado global.
- Tipos del cliente generados desde `api/openapi.json` (por ejemplo, con `openapi-typescript`), no escritos a mano (K29).
- Desarrollo: `npm run dev` con el *proxy* de Vite hacia la API local. Producción: `npm run build` deja los archivos en `src/LabMiddleware.Host/wwwroot`, que la API sirve junto con un *fallback* a `index.html` para las rutas del front.
- **Pruebas del front:** Vitest solo para funciones con lógica de presentación (por ejemplo, filtros o armado de una fila); `npm run lint` y `npm run build` sin errores.

- **Prueba manual guiada:** con `Bs200eSim` y los PDF de ejemplo en una carpeta local que hace de carpeta compartida, un operador sigue un guion (asignar, diluir, elegir repetición, confirmar `167604/5`) desde dos navegadores a la vez; lo que hace uno aparece en el otro sin recargar.
- **Terminado cuando:** pasan las pruebas de la API, todas las pantallas usan el tema de 07 §1.1 sin colores sueltos en los componentes, el front compila sin errores ni advertencias del linter, el guion se completa sin consultar la base a mano, y `dotnet publish` del Host incluye el front compilado.

### H11. Hoja por protocolo
- Verificar la licencia de QuestPDF **antes de empezar** (K13).
- Hoja de 07 §3: orden del PDF, coma decimal, marca única, pendientes, PARCIAL, versión.
- **Pruebas:** comparación de la hoja generada con una referencia aprobada para el protocolo 167541 ficticio.
- **Terminado cuando:** MATI aprueba la hoja de referencia.
- **H11. Resultado (03/12):** hoja como vista imprimible del navegador, sin QuestPDF (decisión de MATI: K13 cerrado).
  - **Reglas** en `Domain/Protocols/ProtocolSheetBuilder` (regla 13): valor elegido o único, `*` si fue editado o es dudoso, "pend." para pendiente, en revisión o sin código (con varios resultados sin elegir, nunca adivina), "otro equipo" en su lugar, paneles con sus ítems con sangría, cuenta del PARCIAL y un resumen SHA-256 del contenido.
  - **Impresiones:** tabla `protocol_print` (migración `AddProtocolPrint`, de solo agregado para `lab_app`), versión única por protocolo.
  - **API:** `GET /api/protocols/{number}/sheet` (vista previa) y `POST /api/protocols/{number}/prints` (registra y devuelve la hoja con su versión). La lista suma `lastPrintedAt` y `changedSincePrint`. El detalle se lee con `ProtocolReader`, compartido con la hoja.
  - **Front:** página de la hoja (sin colores; menú, barra de estado y botones ocultos al imprimir), botón "Hoja" y aviso "cambió desde la impresión" en el detalle, columna "Impreso" en la lista.
  - **Proyecto `Reports` quitado** (estaba vacío).
  - **Pruebas:** 4 de dominio (la hoja del 167541 contra la referencia de 07 §3.1, varios sin elegir, dudoso con marca, resumen) y 1 de API (versiones 1 y 2, aviso tras editar). En el navegador, con el Host real y el PDF de ejemplo: la hoja del 167541 y el registro de la impresión.
  - **Falta:** que MATI apruebe la hoja en papel o PDF.

### H12. Retención y backups
- Purga por jornada (D20) al inicio de cada jornada y al arrancar si quedó pendiente. Script de backup con `pg_dump` y tarea programada.
- **Pruebas:** reloj simulado: resultado de las 6:50 se conserva hasta la jornada D+2; lo sin asignar no se purga; restaurar un backup en una base vacía.
- **Terminado cuando:** pasan las pruebas y el backup se restaura.
- **H12. Resultado (03/12):**
  - **Purga** como en doc 03 §6 (Implementación): `Workday`, `RetentionPurge` con `lab_purge`, `RetentionService` al arrancar y a las 7:00 (`Retention:WorkdayStart`). Un mensaje se borra solo con todo su archivo del diario, y un PDF solo fuera de la ventana del sondeo, porque si no se volverían a cargar.
  - **Aviso:** `StatusDto.overdueCount` y un chip "Sin resolver de jornadas anteriores" en la barra de estado.
  - **Backups:** `tools/deploy/Backup-LabDatabase.ps1` (`pg_dump -Fc` con `lab_owner`, borra los de más de 14 días solo después de un backup bueno), `Register-LabBackupTask.ps1` (tarea diaria a las 6:30, antes de la purga) y `Restore-LabDatabase.ps1` (`pg_restore` en una base vacía). La clave va en el `pgpass.conf` de la cuenta de la tarea.
  - **Pruebas:** 5 de `Workday` (con `es-AR`) y 2 de escenario: se borra el día resuelto con su diario y su PDF, se conserva lo que espera protocolo, y una purga de algo reciente no borra nada. A mano: el Host purga al arrancar sin errores (se encontró y corrigió que Npgsql solo acepta UTC) y el backup de la base de desarrollo incluye datos y permisos.
  - **Desarrollo:** el Host pide `ConnectionStrings:LabMiddlewarePurge` en user secrets (la cadena `purge` de `database.local.json`).
  - **Falta:** que MATI restaure un backup en una base vacía (crearla pide la clave de `postgres`) y defina el destino de los backups (P-D5).

### H13. Empaquetado y despliegue en LABO-05 (sin el equipo)
- En la PC de MATI: primero el front (`npm ci` y `npm run build` en `web/`, que deja los archivos en `wwwroot` del Host), después la publicación `self-contained` para `win-x64` (`dotnet publish src/LabMiddleware.Host -c Release -r win-x64 --self-contained`). Un script en `tools/deploy/` hace los dos pasos en orden, para no publicar nunca un front viejo. Scripts de instalación en `tools/deploy/` (§4).
- Llevar a LABO-05: la carpeta publicada (ya incluye el front), los scripts, el instalador de PostgreSQL y `Bs200eSim`. No hace falta Visual Studio, el SDK de .NET ni Node.js en LABO-05.
- Instalar siguiendo el checklist de §4.2, **con ReceptorLis 2.1 todavía activo**, en otro puerto (por ejemplo 5151) para no interferir con la rutina.
- **Pruebas:** `Bs200eSim` desde la PC de MATI (o desde otra PC de la LAN) manda los sintéticos a LABO-05:5151; los puestos abren la web; se lee un PDF desde la carpeta compartida real.
- **Terminado cuando:** todo lo anterior funciona en LABO-05 y el servicio sobrevive a un reinicio de la PC.
- **H13. Resultado en la PC de desarrollo (04/12):** el paquete y los scripts; la instalación en LABO-05 la hace MATI con la guía [12](12-guia-instalacion-labo-05.md).
  - **Decisiones de MATI:** el servicio corre con un usuario de dominio; las migraciones con `efbundle.exe`; la web en el 8080; versión `1.0.0-rc1` (en `Directory.Build.props`), con merge a `main` y etiqueta `v1.0.0-rc1`.
  - **Servicio de Windows:** paquete `Microsoft.Extensions.Hosting.WindowsServices` (el único nuevo). La raíz del contenido es siempre la carpeta del programa: como servicio, el directorio actual es `System32`. El registro va al Visor de eventos (origen `LabMiddleware`, lo crea el instalador) y al arrancar dice la versión.
  - **Paquete:** `tools/deploy/Publish-LabMiddleware.ps1` arma `artifacts\LabMiddleware-<versión>.zip` (fuera de git) con `app` (Host autocontenido con el front), `migraciones\efbundle.exe`, `simulador` (Bs200eSim con sus mocks), `instalacion` (scripts y plantilla) y la guía.
  - **Scripts nuevos:** `Install-LabMiddleware.ps1` (carpetas, permisos, derecho de iniciar sesión como servicio, origen del registro, `pgpass.conf`, migraciones, servicio con inicio retrasado y reinicio ante fallas), `Update-LabMiddleware.ps1` (§4.3), `Update-LabDatabase.ps1`, `Set-LabFirewall.ps1`, `Wait-LabMiddleware.ps1` y la plantilla `appsettings.Production.example.json`. La tarea de backup ahora corre con la cuenta del servicio, sin sesión abierta, y toma la clave de `config\pgpass.conf`.
  - **Verificación:** `dotnet test` y el front en verde; el `.exe` publicado, arrancado desde otra carpeta en `Production` contra la base de desarrollo, sirve la API y la web, registra la versión y purga; el simulador publicado recibe sus 12 ACK; `efbundle.exe` reconoce la base al día; los 10 scripts compilan. **No se corrieron** los scripts que piden administrador (servicio, permisos, firewall, tarea): los ensaya MATI ([12](12-guia-instalacion-labo-05.md) §0).

### H14. Sesión de prueba con el equipo
Con el BS-200E **fuera de la rutina** ([08](08-pruebas-y-riesgos.md) §2.5):
1. Detener y deshabilitar ReceptorLis 2.1. Cambiar el middleware al puerto 5150.
2. Verificar en el equipo: IP 172.16.0.187, puerto 5150, "Habilitar LIS" marcado.
3. Correr muestras de prueba (con PDF de protocolos de prueba en la carpeta compartida) que cubran: rutina normal, `DIL 1/5`, `167604/5`, una repetición, una dilución automática forzada, una orina de 24 h con clearance, una LDL calculada y una directa, un control de albúmina, "Cód bar" vacío, un nombre con tilde o ñ.
   **Prioridad:** la dilución automática forzada (P-D2, D33). Guardar todos los bytes de esa muestra en `datos-locales/` y anotar cuántos mensajes llegaron, cuándo y con qué `OBX-5`, `OBX-8` y `OBX-11`.
4. Detener el middleware con un resultado en curso y observar qué hace el equipo sin ACK.
5. Anotar cada hallazgo en la base técnica y en los documentos; ajustar el parser si hace falta.
- **Terminado cuando:** los pendientes de [10](10-documento-final.md) §4.1 están resueltos o reprogramados con motivo.

### H15. Marcha en paralelo
- Días de rutina usando la hoja del middleware **y** los tickets del equipo, comparando cada valor (08 §2.6).
- **Terminado cuando:** el laboratorio decide dejar los tickets. Plan de vuelta atrás: detener el servicio y volver a habilitar ReceptorLis 2.1.

## 4. Despliegue en la PC host

### 4.1 ¿Es portable?

El programa sí: la publicación `self-contained` incluye .NET y el front React ya compilado (archivos estáticos), así que **no hay que instalar .NET ni Node.js** en LABO-05; se copia una carpeta. Pero el sistema completo **no es portable** en el sentido de "copiar y usar": necesita una configuración única en la PC (base de datos, servicio, firewall, permisos sobre la carpeta compartida). Esa configuración se hace con un script de PowerShell del repositorio, para que mudarse de PC sea repetir el script y copiar la configuración (D29).

### 4.2 Checklist de instalación

| # | Paso | Cómo se verifica |
|---|---|---|
| 1 | Confirmar Windows 10 de 64 bits actualizado y espacio en disco | `winver`, propiedades del sistema |
| 2 | **IP fija** 172.16.0.187 en LABO-05 (no DHCP) | `ipconfig /all` |
| 3 | Sincronización de hora con un servidor de la red o de Windows | `w32tm /query /status` |
| 4 | Energía: sin suspensión ni hibernación; UPS si hay | Plan de energía |
| 5 | Instalar **PostgreSQL 17** (la misma versión mayor que en desarrollo, §1.1) con el instalador oficial de EDB, sin Stack Builder. EDB bloquea las descargas por script: el instalador se baja con el navegador. El instalador deja `listen_addresses = '*'`: cambiarlo a `'localhost'` en `data\postgresql.conf` y reiniciar el servicio (D3) | Servicio en ejecución; `pg_isready -h localhost` acepta y desde la IP de la LAN no responde |
| 6 | Crear base y roles (dueño, aplicación y purga) con `tools/deploy/New-LabDatabase.ps1`; aplicar las migraciones con el rol dueño | El rol de aplicación no puede borrar en tablas inmutables |
| 7 | Crear carpetas: `C:\LabMiddleware\app`, `diario`, `pdf-copias`, `backups`, `config`, `scripts` (lo hace `Install-LabMiddleware.ps1`). El registro va al Visor de eventos, no a archivos | Existen y el servicio puede escribir |
| 8 | Copiar la publicación `self-contained` a `app` (incluye el front compilado en `app\wwwroot`). **No** instalar Node.js, IIS ni otro servidor web | Existe `app\wwwroot\index.html`; al arrancar, el Visor de eventos (Aplicación, origen `LabMiddleware`) dice "LabMiddleware <versión> iniciado" |
| 9 | Completar `appsettings.Production.json`: puerto del equipo (5150), IP autorizadas (172.16.0.113), ruta UNC de la carpeta de PDF, puerto web (por ejemplo 8080), cadenas de conexión de `lab_app` (`LabMiddleware`) y de `lab_purge` (`LabMiddlewarePurge`), hora de jornada (`Retention:WorkdayStart`, 07:00) | Revisión del archivo |
| 10 | **Cuenta del servicio:** una cuenta de Windows con permiso de **lectura** sobre la carpeta compartida de PDF. La cuenta por defecto del sistema (LocalSystem) normalmente no puede leer carpetas de red | El servicio lista la carpeta (pantalla de estado) |
| 11 | Registrar el **servicio de Windows**: inicio automático (retrasado), reinicio automático ante fallas | `sc.exe query`, reiniciar la PC y verificar |
| 12 | **Firewall:** entrada TCP 5150 solo desde 172.16.0.113; entrada del puerto web solo desde la red de los puestos | Simulador desde otra PC rechazado en 5150; web accesible desde los puestos |
| 13 | **Apagar ReceptorLis 2.1** y deshabilitar su inicio automático (en H14, no antes). Dejarlo instalado como vuelta atrás | Puerto 5150 libre antes de iniciar el middleware (`netstat -ano`) |
| 14 | Backup diario: `pgpass.conf` con la clave de `lab_owner` en la cuenta de la tarea y `tools/deploy/Register-LabBackupTask.ps1 -Destination <otro disco o PC>` | Restauración de prueba con `Restore-LabDatabase.ps1` en una base vacía |
| 15 | Acceso directo a `http://LABO-05:8080` en los 4 puestos (navegador actual: Chrome o Edge) | Se abre la web en cada puesto y `http://LABO-05:8080/api/status` responde |
| 16 | Actualizaciones de Windows fuera del horario de trabajo | Configuración de Windows Update |

### 4.3 Actualizar una versión
Detener el servicio (con el equipo en espera), hacer backup, reemplazar `app` (backend y front van juntos en la misma publicación), aplicar migraciones, iniciar, verificar estado. Mientras el servicio está detenido el equipo no recibe ACK: qué hace en ese caso se ve en H14. Lo hace `Update-LabMiddleware.ps1` ([12](12-guia-instalacion-labo-05.md) §10).

## 5. Orden y paralelismo

```mermaid
flowchart LR
  H0 --> H1 --> H2 --> H3 --> H4 --> H5
  H1 --> H7
  H5 --> H6 --> H8
  H7 --> H8 --> H9 --> H10 --> H11 --> H12 --> H13 --> H14 --> H15
```

H2 a H4 (equipo) y H7 (PDF) son independientes y pueden avanzar en paralelo después de H1. Sin estimaciones de tiempo: dependen de cuánto se pueda dedicar y de las revisiones.
