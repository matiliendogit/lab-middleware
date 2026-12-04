# Middleware de laboratorio (BS-200E)

Capa intermedia entre el autoanalizador de química Mindray BS-200E y el LIS del laboratorio. Recibe resultados por TCP/HL7, lee los PDF de protocolo de una carpeta compartida, cruza resultados con protocolos y genera una hoja por protocolo. **No es fuente de verdad:** los bioquímicos validan en el LIS.

## Documentos (son la especificación)

- `docs/10-documento-final.md`: resumen de lo decidido y lo pendiente. Leerlo primero.
- `docs/11-plan-de-implementacion.md`: hitos H0 a H15. **Trabajar un hito por vez, en orden**, salvo que se pida otro.
- `docs/base_recepcion_BS-200E.md`: comportamiento real del equipo y requisitos R1 a R38.
- `docs/00` a `docs/09`: detalle por tema. Si el código y un documento difieren, corregir uno de los dos en el mismo cambio y decirlo.

Marcas en los documentos: **[Hecho]** observado, **[Manual]** del manual del equipo, **[Lab]** dicho por el laboratorio, **[Decisión]** decidido por el usuario, **[Propuesta]** del diseño, **[Supuesto]** a verificar, **[Pendiente]** no se sabe. Nunca implementar un **[Pendiente]** como si fuera un hecho: dejarlo configurable o mandar el caso a revisión.

## Reglas que no se negocian

1. **El ACK nunca espera a la base ni a la web.** Bytes al diario con escritura forzada a disco, después ACK, después todo lo demás (R8, R11, R12).
2. **El ACK es byte a byte el del manual** (anexo B de la base), salvo `MSH-7`, `MSH-10`, `MSA-2`, `MSH-5`, `MSH-6` y `MSH-16`. Nunca responder `AE` ni `AR`.
3. **Separar mensajes por el marco**, no por lecturas TCP (R5).
4. **Decimales:** `decimal`, nunca `double`; parseo con `CultureInfo.InvariantCulture`. Las pruebas corren también con cultura `es-AR` (R24). En pantalla y en la hoja, coma decimal sin separador de miles (D21). La API manda los valores de resultados **como texto ya formateado**; el front nunca los convierte a número ni calcula con ellos (K28).
5. **Lo recibido es inmutable.** Las ediciones crean versiones nuevas; el original siempre queda.
6. **Nunca asignar solo si hay duda.** Asignación automática solo con coincidencia exacta y única (D30). El resto va a "sin asignar" con propuesta.
7. **El middleware no calcula determinaciones**: las calcula el equipo (D23).
8. **Códigos como texto exacto** (`015` no es `15`). La variante de reactivo nunca se deduce del código: sale del mapeo (doc 09).
9. **Nada fijo en el código** que dependa de la PC: IP, puertos, rutas, conexión, hora de jornada van en `appsettings` (D29).
10. **Pruebas con bytes reales** del equipo (R38), nunca con el simulador viejo de ReceptorLis. Los bytes reales viven en `datos-locales/` y sus pruebas llevan la categoría `DatosLocales`: se saltean solas si la carpeta no existe.
11. **Ningún dato de prueba real o capturado va a git**, aunque el repositorio sea privado (decisión de MATI). En el repositorio solo hay mocks sintéticos (`tests/mocks/`) y la guía `tests/mocks/README.md`. Todo lo demás va a `datos-locales/`, que está en `.gitignore`. Antes de cada commit, verificar que `git status` no muestre nada de ahí.
12. **No construir de más:** interfaces para lo previsto (otros equipos, otras entradas de pedidos, envío al LIS), implementaciones solo para el BS-200E y los PDF. La visión a largo plazo (LIS híbrido, app de stock PWA) no se construye ahora.
13. **Las reglas de negocio viven en el backend.** El front muestra y manda acciones; no decide asignaciones, factores, redondeos ni estados.

## Estilo de código

El código lo tiene que poder leer y mantener **un programador junior**. Cuando dos criterios choquen, gana la claridad.

- **Simple primero.** La solución más directa que cumpla el documento. Nada de complejidad "por si acaso".
- **Pasos explícitos** (pedido de MATI, 02/12). En una función compleja, cada paso va en su propia línea o en un método con un nombre que diga qué hace. No se encadenan LINQ largos, ternarios anidados ni expresiones "ingeniosas" para ahorrar líneas. Corto es bueno solo si se entiende de una lectura.
- **Abstraer solo donde hay una variación real.** Hoy son: el adaptador de cada equipo (`IInstrumentAdapter`), la entrada de pedidos (`IOrderSource`), el reloj (`TimeProvider` de .NET, no una interfaz propia; decisión de MATI, 02/12; sirve para probar la jornada de 7:00 y la hora del ACK) y el acceso a datos que el núcleo necesita. **No** crear interfaces con una sola implementación "por SOLID", ni repositorios genéricos, ni mediadores, ni CQRS, ni fábricas de fábricas.
- **SOLID con criterio:** una responsabilidad por clase y por método; depender de abstracciones solo en las fronteras de arriba; no forzar patrones donde una función alcanza.
- **Clean code:** nombres que digan qué es (`ProtocolNumberParser`, no `Helper`), métodos cortos, sin números mágicos (constantes con nombre, por ejemplo `VerticalTab = 0x0B`), sin código muerto ni comentado.
- **Comentarios justos y suficientes:** explican el **porqué**, no el qué. Cuando una regla viene de un documento, citarla: `// R12: no confirmar sin guardar los bytes`. Un comentario por bloque no obvio; ninguno en lo evidente.
- **Errores:** no tragar excepciones. Lo que no se entiende va a revisión, con motivo, y queda en el registro.
- **Asincronía:** `async`/`await` de punta a punta con `CancellationToken`; nada de `.Result` ni `.Wait()`.
- **Pruebas:** **NUnit** (decisión de MATI, 02/12). Nombres que digan el caso (`Ack_IsByteIdenticalToManual_ExceptTimestamp`), Arrange/Act/Assert, una idea por prueba. Las que usan `datos-locales/` llevan `[Category("DatosLocales")]` y se saltean con `Assert.Ignore` si la carpeta no existe; las que usan PostgreSQL llevan `[Category("BaseDeDatos")]` y se saltean si falta `database.local.json` (si está y la base no responde, fallan); la cultura `es-AR` se fija con `[SetCulture("es-AR")]` o con un fixture por cultura.
- **Idioma de los nombres:** **inglés** para todo identificador: clases, métodos, variables, tablas y columnas de la base (decisión de MATI, 02/12). Comentarios, commits y textos al usuario, en español. Los nombres en español de los documentos (por ejemplo, las tablas de [03](docs/03-modelo-de-datos.md)) son conceptuales: se traducen al implementarlos (`mensaje_crudo` → `raw_message`).

### Front (React + TypeScript, carpeta `web/`)

Las mismas ideas, aplicadas al front:

- **TypeScript estricto** (`"strict": true`), sin `any`. Los tipos de la API se **generan** desde `api/openapi.json`; no se escriben a mano.
- **Componentes de función y hooks.** Un componente por archivo, en PascalCase, con el mismo nombre que el archivo (`ProtocolDetail.tsx`). Si un componente pasa de unas 150 líneas o hace dos cosas, se parte.
- **Estructura fija:** `src/pages/` (una por pantalla de 07), `src/components/` (solo lo que se reutiliza de verdad), `src/api/` (todas las llamadas HTTP; ningún `fetch` fuera de ahí).
- **Estado simple:** `useState` local primero; datos del servidor con **TanStack Query** (confirmada en H10, con consulta cada 5 s en lugar de SignalR). Nada de Redux ni contextos globales "por si acaso".
- **Componentes: Material UI (MUI)**, la única librería de UI (D32). Colores **solo desde el tema** (`web/src/theme.ts`, copia de docs/07 §1.1: blanco, gris y azul): usar `color="primary"`, `"error"`, `"warning"`, etc., nunca colores sueltos como `#f00` en un componente. El color nunca es la única señal de un estado: siempre con texto o ícono. Sin CSS propio extenso ni otras librerías de componentes.
- **Abstraer cuando hay repetición real** (tres veces), no antes: nada de componentes genéricos configurables con diez *props*.
- **Sin lógica de negocio** (regla 13) y **sin aritmética con resultados** (regla 4).
- **Textos al usuario en español**, fechas y horas con una única función de formato.
- **Dependencias:** no agregar paquetes npm sin un motivo concreto; cada paquete nuevo se menciona en el resumen del hito.
- **Calidad:** el linter de la plantilla de Vite (desde H10b es **oxlint**, sin Prettier); `npm run lint` y `npm run build` sin errores. Pruebas con Vitest solo donde hay lógica de presentación. TypeScript 5.9 en `web/`: `openapi-typescript` todavía no soporta la 7.
- **Idioma de los nombres en el código:** inglés, igual que el backend. Comentarios y mensajes al usuario, en español.

## Entorno

- .NET 10 SDK, Windows 10/11 de 64 bits. Proyecto principal: `src/LabMiddleware.Host` (API REST + servicio de Windows).
- Interfaz: **front React + TypeScript (Vite)** en `web/`, que consume la API del Host (D31). La API sirve el front compilado desde `src/LabMiddleware.Host/wwwroot`. Node.js LTS solo en la PC de desarrollo; nunca en LABO-05. Componentes MUI con el tema de docs/07 §1.1 (D32).
- Contrato de la API: `api/openapi.json`, generado por el Host y versionado en git.
- PostgreSQL **17** local para desarrollo (la misma versión mayor que en LABO-05; la 18 no está probada en Windows 10, ver docs/11 §1.1), escuchando solo en `localhost`. Cadenas de conexión y claves nunca en el repositorio:
  - Bases y roles: `tools/deploy/New-LabDatabase.ps1` (una vez por base, con el usuario `postgres`). En desarrollo hay tres bases: `lab_middleware` (el Host), `lab_middleware_test` (`LabMiddleware.Persistence.Tests`) y `lab_middleware_test_scenarios` (`LabMiddleware.Scenarios.Tests`). Las pruebas tienen bases separadas porque `dotnet test` corre los proyectos en paralelo.
  - El Host lee `ConnectionStrings:LabMiddleware` (rol `lab_app`) de *user secrets*.
  - `database.local.json`, en la raíz y fuera de git (`*.local.json`), tiene las cadenas de los tres roles para desarrollo (`development`) y pruebas (`test`).
- Migraciones (EF Core, decisión de MATI del 03/12): siempre con el rol dueño `lab_owner`, nunca desde el servicio. `dotnet tool restore` una vez; `dotnet ef migrations add <Nombre> --project src/LabMiddleware.Persistence --output-dir Migrations` para crear una; `tools/dev/Update-DevDatabase.ps1` para aplicarlas a la base de desarrollo (las pruebas preparan la suya solas).
- Catálogo de prácticas y mapeo de pruebas (H6): la semilla es `src/LabMiddleware.Persistence/Seed/bs200e-catalog.json` y la carga la migración `AddTestCatalog` una sola vez. Antes de producción, para cambiarla: editar el JSON (las pruebas de `CatalogSeedTests` lo comparan con el doc 09) y recrear la base de desarrollo. Una vez en producción, los cambios se hacen desde la web (H10), nunca editando el JSON.
- Comandos backend: `dotnet build`, `dotnet test`, `dotnet run --project src/LabMiddleware.Host`.
- Comandos front (desde H10, en `web/`): `npm install`, `npm run dev` (con *proxy* a la API local), `npm run lint`, `npm run test`, `npm run build` (deja el resultado en `wwwroot` del Host, fuera de git), `npm run gen:api` (tipos desde `api/openapi.json` después de cambiar la API).
- Simulador: `dotnet run --project tools/Bs200eSim -- <comando>` (ver doc 11, H4).
- Paquete para LABO-05 (H13): `.\tools\deploy\Publish-LabMiddleware.ps1` deja `artifacts\LabMiddleware-<versión>.zip` (fuera de git); la versión está en `Directory.Build.props`. La instalación y las actualizaciones siguen `docs/12-guia-instalacion-labo-05.md`.
- Datos de prueba reales: `datos-locales/` (ver `tests/mocks/README.md`).
- Protocolos PDF (H7): sección `PdfFolder` de appsettings. En desarrollo, el Host lee `pdf-entrada` y copia a `pdf-copias`, las dos junto al programa (`bin/`, fuera de git). Solo toma los PDF modificados en las últimas 48 h. Los PDF mock de las pruebas se generan con `tests/Shared/Pdf` (copian los 2 ejemplos, con un DNI inventado). Ningún PDF va a git.

## Flujo de git

Repositorio remoto privado: `https://github.com/matiliendogit/lab-middleware.git`. Git Flow simplificado (decisión de MATI, 02/12):

- `main`: estable. Solo recibe merges de `develop` cuando MATI da por cerrado un hito o una parte grande. **Nunca** commits directos, y el merge a `main` solo cuando MATI lo pide.
- `develop`: integración. Recibe los merges de las ramas de trabajo.
- Ramas de trabajo, siempre desde `develop`, en minúscula y kebab-case: `feature/h0-esqueleto-solucion`, `fix/<desc>`, `docs/<desc>`, `chore/<desc>`, `test/<desc>`.
- Commits con **Conventional Commits**, en español, con el hito como ámbito cuando lo hay: `feat(h2): separar mensajes por marco MLLP`, `test(h3): lectura de PID-5 con cultura es-AR`, `docs: corregir criterio de LDL en doc 03`.
- Merges con `--no-ff`, para que cada rama quede visible en el historial.
- Las ramas de trabajo se suben a GitHub y quedan ahí después del merge (decisión de MATI, 02/12).
- `*.bin` y `*.pdf` son binarios en `.gitattributes`: los mocks viajan byte a byte (R8, R38). No quitarlo.

## Cómo cerrar un hito

1. Todas las pruebas en verde (`dotnet test`; si el hito toca `web/`, también `npm run lint`, `npm run test` y `npm run build`).
2. Cumplido el "Terminado cuando" del hito en el doc 11.
3. Commits en la rama `feature/h<N>-…` con el formato de arriba, merge `--no-ff` a `develop` y push. El paso a `main` lo decide MATI.
4. Resumen corto al usuario: qué se hizo, cómo se verificó, qué quedó pendiente o qué difiere del documento.
