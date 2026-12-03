# 02. Arquitectura general

## 1. Principios

1. **El ACK nunca depende de la base ni de la interfaz** (R11, R12). La recepción escribe los bytes en disco, confirma y recién después entrega el mensaje al resto del sistema.
2. **El núcleo de dominio no conoce TCP, HL7 ni PDF.** Trabaja con resultados normalizados y protocolos virtuales. Los formatos viven en los bordes (adaptadores).
3. **Lo recibido es inmutable; la interpretación es editable con historial** (D6, R37).
4. **Nada dudoso se resuelve solo** (D11). El sistema sugiere; el operador decide.
5. **Fronteras explícitas, despliegue simple** (D2). Un proceso hoy; cada frontera está pensada para poder separarse mañana.

**Advertencia sobre construir de más.** La posibilidad de evolucionar a un LIS completo justifica las fronteras, no la funcionalidad. Las interfaces se definen ahora porque cuestan poco; las implementaciones alternativas (HL7 de entrada, envío al LIS, otros equipos, usuarios) no se construyen hasta que haya un caso real. Una interfaz con una sola implementación está bien; una implementación sin uso, no.

## 2. Vista de módulos

```mermaid
flowchart LR
  subgraph Bordes_de_entrada["Bordes de entrada"]
    A1["Adaptador BS-200E<br/>(TCP, MLLP, HL7 2.3.1)"]
    A2["Futuros adaptadores<br/>(hematología, gases, iono, hemocultivos)"]
    P1["Entrada de pedidos: PDF<br/>(carpeta compartida)"]
    P2["Futuras entradas de pedidos<br/>(HL7, API de un LIS propio)"]
  end

  J[("Diario en disco<br/>bytes crudos")]
  Q["Cola interna<br/>recepción → procesamiento"]

  subgraph Nucleo["Núcleo de dominio"]
    N1["Normalización<br/>(resultado recibido)"]
    N2["Agrupación por muestra"]
    N3["Protocolos virtuales"]
    N4["Cruce y asignación"]
    N5["Interpretación y ediciones"]
    N6["Revisión / sin asignar"]
  end

  DB[("PostgreSQL")]

  subgraph Salidas
    S1["API HTTP"]
    S2["Web interna"]
    S3["Hoja por protocolo<br/>(PDF / impresión)"]
    S4["Futuro: envío al LIS"]
  end

  A1 --> J --> Q --> N1
  A2 -.-> J
  P1 --> N3
  P2 -.-> N3
  N1 --> N2 --> N4
  N3 --> N4 --> N5
  N4 --> N6
  Nucleo <--> DB
  S1 --> Nucleo
  S2 --> S1
  S3 --> Nucleo
  S4 -.-> Nucleo
```

Las líneas punteadas son puertos previstos sin implementación en la versión 1.

### Responsabilidades

| Módulo | Hace | No hace |
|---|---|---|
| **Adaptador de equipo** | Escucha, separa mensajes por el marco, escribe en el diario, responde el ACK, parsea y produce un resultado normalizado. | No conoce protocolos, PDF ni la base de la interpretación. |
| **Diario** | Guarda los bytes de cada mensaje, en orden, de solo agregado, con escritura forzada a disco. Es la fuente para recuperar lo que la base no llegó a guardar. | No se edita nunca. |
| **Cola interna** | Desacopla recepción de procesamiento. Si el procesamiento está lento o caído, la recepción sigue confirmando. | No es la fuente de verdad: si se pierde, se reconstruye desde el diario. |
| **Normalización** | Convierte el resultado del adaptador en filas de la capa inmutable. | No interpreta ni asigna. |
| **Agrupación por muestra** | Aplica R21 y D24 (varias muestras por protocolo, sin bloquear). | No decide a qué protocolo va. |
| **Protocolos virtuales** | Recibe pedidos normalizados desde cualquier entrada de pedidos. | No sabe que vienen de un PDF. |
| **Cruce y asignación** | Vincula muestras y resultados con determinaciones pedidas, en ambos órdenes de llegada. Sugiere candidatos. | No asigna cuando hay duda. |
| **Interpretación y ediciones** | Valor mostrado, redondeo, factor de dilución, marcas, motivos, historial. | No toca la capa inmutable. |
| **Revisión / sin asignar** | Lleva los casos que esperan una decisión humana. | No los cierra solo. |
| **API HTTP** | API REST (JSON) con contrato OpenAPI. Única vía de acceso al núcleo desde afuera (front React hoy; LIS, app de stock u otros clientes mañana). Sirve también los archivos compilados del front. | No contiene reglas de negocio: llama al núcleo. |
| **Web interna** | Front React (TypeScript) con las pantallas para los 4 puestos. | No accede a la base ni aplica reglas de cruce, dilución o redondeo: muestra lo que da la API y manda acciones. |
| **Hoja por protocolo** | Genera el PDF de un protocolo en un momento dado. | No guarda estado propio. |

## 3. Contratos entre módulos

Se definen en términos de datos, no de código.

### 3.1 Adaptador de equipo

Todo adaptador cumple el mismo contrato, para que sumar un equipo sea sumar un adaptador:

| Responsabilidad | Entrada | Salida |
|---|---|---|
| Recibir bytes | Flujo de la conexión (TCP; a futuro, serie RS-232) | Mensajes completos separados por el marco del equipo |
| Persistir antes de confirmar | Mensaje completo | Registro en el diario con identificador y posición |
| Confirmar | Mensaje persistido | ACK con el formato exacto del equipo |
| Normalizar | Mensaje persistido | Uno o más **resultados normalizados**, o un **control de calidad**, o un **mensaje no interpretable** |

**Resultado normalizado** (independiente del equipo):

| Campo | Descripción | En el BS-200E |
|---|---|---|
| equipo | Identificador del equipo configurado | `BS-200E` |
| mensaje_id | Referencia al mensaje crudo | — |
| identificacion_muestra_texto | Texto tal como llegó | `PID-5` |
| numero_muestra_equipo | Número interno del equipo | `OBR-3` |
| momento_muestra_equipo | Hora de la muestra según el equipo, como texto | `OBR-7` |
| urgente | Sí/No | `OBR-5` |
| tipo_muestra | Texto | `OBR-15` |
| codigo_prueba_equipo | Código | `OBX-3` |
| nombre_prueba_equipo | Solo para mostrar | `OBX-4` |
| tipo_valor | Numérico o texto | `OBX-2` (`NM`/`ST`) |
| valor_texto | Tal como llegó | `OBX-5` |
| valor_decimal | Conversión exacta, si es numérico | R23, R24 |
| unidad | Del equipo | `OBX-6` |
| rango_referencia, marca, estado | Texto | `OBX-7`, `OBX-8`, `OBX-11` |
| indicador_dilucion_auto | Sí/No/Desconocido | **[Pendiente] P-D2** |
| horas | Llegada (reloj host), generación y muestra (reloj equipo), diferencia de relojes | R28 |

**Previsión para hemocultivos y cualitativos:** `tipo_valor` = texto cubre resultados como "positivo/negativo" (R26). Hemocultivos probablemente informe estados que cambian con el tiempo (por ejemplo, negativo preliminar y luego positivo); el contrato permite varios resultados de la misma prueba y muestra, que es el mismo mecanismo de R18. No se diseña más hasta tener el manual de ese equipo. [Supuesto]

### 3.2 Entrada de pedidos

Toda entrada de pedidos entrega un **pedido normalizado**: número de protocolo, fecha, datos del paciente que haya, lista de determinaciones (código y nombre LIS), referencia al documento de origen. El núcleo no sabe si vino de un PDF, de HL7 o de una API.

### 3.3 Salidas

La hoja por protocolo y la API leen el estado de la interpretación. Un futuro envío al LIS sería otra salida que lee lo mismo; no cambia el núcleo.

## 4. Flujo de un resultado

```mermaid
sequenceDiagram
  autonumber
  participant EQ as BS-200E
  participant AD as Adaptador
  participant JR as Diario (disco)
  participant CO as Cola interna
  participant NU as Núcleo
  participant DB as PostgreSQL
  participant WEB as Web

  EQ->>AD: <VT>MSH…OBX…<FS><CR>
  AD->>AD: separar por marco (R5)
  AD->>JR: agregar bytes + forzar a disco (R8)
  JR-->>AD: ok (posición)
  AD->>EQ: ACK en una sola escritura (R9, R13)
  AD->>CO: mensaje (id, posición)
  Note over AD,CO: hasta acá no se toca la base (R11)
  CO->>NU: procesar
  NU->>NU: parsear, distinguir paciente / control (R14)
  NU->>DB: capa inmutable
  NU->>NU: agrupar (R21), cruzar con protocolos
  NU->>DB: capa de interpretación / revisión
  NU-->>WEB: aviso de cambio (actualización en vivo)
```

**Recuperación.** Al iniciar, el sistema compara el diario con la base: todo mensaje del diario que no figure en la base se vuelve a procesar. El procesamiento es idempotente por (archivo de diario, posición). Así, si el proceso se cae entre el ACK y la base, no se pierde nada.

**Implementado en H5b (03/12):** la "cola interna" es el diario mismo. `Bs200eJournalIngestion` (`Instruments.Bs200e/Ingestion`) lo lee cada 1 s y guarda lo nuevo con `IReceivedMessageStore`; al arrancar vuelve a recorrer todos los archivos y la base saltea lo que ya tiene (índice único por equipo, archivo y posición). Si la base no responde, reintenta cada 5 s desde el mismo lugar. Así el flujo normal, la recuperación y la puesta al día después de una caída son el mismo código, y el receptor no conoce ni espera a la ingesta.

## 5. Despliegue y red

### 5.1 Despliegue

```mermaid
flowchart TB
  subgraph Host["PC host (siempre encendida, Windows)"]
    SVC["Servicio de Windows: Middleware<br/>(adaptadores + núcleo + API +<br/>front React compilado)"]
    PG[("Servicio de Windows: PostgreSQL")]
    JD[/"Carpeta del diario"/]
    SVC --> PG
    SVC --> JD
  end
  BSPC["PC del BS-200E<br/>(Windows 7, software del equipo)"]
  SH[/"Carpeta compartida de PDF<br/>(la genera el LIS)"/]
  P1["Puesto 1"]
  P2["Puesto 2"]
  P3["Puesto 3"]
  P4["Puesto 4"]

  BSPC -- "TCP, puerto configurable (hoy 5150)" --> SVC
  SVC -- "lectura periódica (SMB)" --> SH
  P1 & P2 & P3 & P4 -- "HTTP en la LAN" --> SVC
```

| Elemento | Propuesta | Origen |
|---|---|---|
| PC host | **LABO-05 por ahora** (Windows 10 de 64 bits, 172.16.0.187); puede cambiar. IP, puertos, rutas, conexión a la base y hora de jornada van en configuración (D29). Antes de iniciar, apagar ReceptorLis 2.1: no pueden escuchar los dos el puerto 5150. | [Lab] D29 |
| Proceso | Un servicio de Windows que arranca solo con la PC y se reinicia si se cae. | [Decisión] D2 + [Propuesta] |
| Base | PostgreSQL como servicio de Windows, escuchando solo en `localhost`. Nadie más que el middleware se conecta. | [Decisión] D3 + [Propuesta] |
| Diario | Carpeta local del host, en disco local (no de red). | [Propuesta] |
| Web | La API sirve el front React **ya compilado** (archivos estáticos) desde el mismo proceso, en la LAN, sin internet. No se instala Node.js, IIS ni otro servidor web en la PC host. | [Decisión] D31 |
| Actualización | Detener servicio, reemplazar binarios, migrar base, iniciar. Mientras el servicio está detenido el equipo no recibe ACK. **[Pendiente]** qué hace el equipo en ese caso (P8 de la base); hacerlo con el equipo en espera. | [Pendiente] P-D5 |
| Backups | Volcado diario de PostgreSQL a otro disco o PC. Dado que la retención es de 24 h, el backup protege el día en curso, no un histórico. | [Pendiente] P-D5 |

### 5.2 Red

**Hoy [Hecho]:** el BS-200E envía desde su PC (172.16.0.113) como cliente TCP al receptor en LABO-05 (172.16.0.187:5150). Ambas están en la misma red. Los demás equipos están aislados **[Decisión]** (información del usuario).

**Propuesta para cuando se sumen equipos:**

```mermaid
flowchart LR
  subgraph Red_equipos["Subred de equipos (propia, IP fijas)"]
    SW["Switch"]
    E1["PC BS-200E"]
    E2["Equipo 2 (futuro)"]
    E3["Equipo 3 (futuro)"]
  end
  subgraph Host["PC host"]
    NIC1["Placa de red 1"]
    NIC2["Placa de red 2"]
  end
  LAN["LAN del laboratorio<br/>(puestos, carpeta compartida)"]

  E1 --- SW
  E2 --- SW
  E3 --- SW
  SW --- NIC1
  NIC2 --- LAN
```

| Decisión de red | Motivo | Comentario crítico |
|---|---|---|
| Subred propia para equipos | Los equipos (y sus PC, como la del BS-200E con Windows 7) quedan fuera de la LAN general. | Windows 7 no recibe parches de seguridad: aislarla es una mejora real, no cosmética. |
| IP fijas | R1 exige aceptar solo IP autorizadas. | — |
| Host con dos placas | Una hacia equipos, otra hacia la LAN. Sin ruteo entre ellas. | Si no hay dos placas, alcanza con una sola red y la lista de IP autorizadas de R1, con menos aislamiento. |
| Sin internet | [Decisión] | Las actualizaciones se instalan a mano. |

**[Supuesto] a verificar:** que los demás equipos puedan hablar por Ethernet. Algunos analizadores solo tienen RS-232; en ese caso hace falta un conversor serie-Ethernet o un cable al host, y el adaptador de ese equipo leerá de un puerto serie. El contrato del §3.1 lo permite.

**Transición desde ReceptorLis 2.1 (P-D8, Q6).** El equipo manda a una sola IP y puerto. Para pasar al middleware hay que cambiar la IP en la pestaña LIS del equipo (o correr el middleware en LABO-05 y apagar el receptor). Se propone una etapa en paralelo **sin el equipo**: el middleware se prueba con los bytes reales del anexo A reproducidos por un simulador corregido (R38), y recién después se cambia la IP.

## 6. Stack

| Capa | Elección | Origen | Comentario |
|---|---|---|---|
| Plataforma | .NET 10 LTS | [Decisión] D4 con corrección | .NET 8 ya no tiene soporte (fin 10/11/2026). **Requiere Windows 10 u 11 de 64 bits en la PC host** (Q20). |
| Servicio | Host genérico de .NET como servicio de Windows | [Propuesta] | — |
| TCP | Sockets de .NET con lectura asíncrona y búfer propio para el marco | [Propuesta] | R5 |
| Base | PostgreSQL (versión mayor vigente) | [Decisión] D3 | — |
| Acceso a datos | Biblioteca de acceso a PostgreSQL de .NET con migraciones versionadas | [Propuesta] | Elegir una (por ejemplo, Entity Framework Core o Dapper); no es decisión de arquitectura. |
| Decimales | Tipo `decimal` de .NET y `numeric` de PostgreSQL, conversión con cultura invariante | R24 | — |
| API | ASP.NET Core en el mismo proceso: API REST (JSON) con contrato **OpenAPI** generado por ASP.NET Core y guardado en el repositorio | **[Decisión] D31** | Los valores de resultados viajan como **texto** ya formateado (más el número exacto como texto si hace falta), nunca como número de JavaScript (K28). Errores con el formato estándar de ASP.NET Core (`ProblemDetails`); conflicto de edición entre puestos como `409`. |
| Front | **React + TypeScript con Vite**, en la carpeta `web/` del mismo repositorio. Se compila a archivos estáticos que la API sirve | **[Decisión] D31** | Componentes con **MUI** y tema blanco, gris y azul (**[Decisión] D32**, [07](07-interfaz-y-salida.md) §1.1). Node.js solo en la PC de desarrollo. |
| Tiempo real | **SignalR** desde la API, solo con avisos chicos ("cambió el protocolo X"); el front vuelve a pedir los datos a la API | [Propuesta] | Si en H10 resulta innecesario, alcanza con consultar cada pocos segundos. Los datos nunca viajan por SignalR: la API REST es la única fuente. |
| PDF entrada | PdfPig | [Decisión] | Licencia Apache 2.0. |
| PDF salida | QuestPDF o equivalente | [Decisión] | Revisar licencia (D4). |
| Registro técnico | Archivos de registro rotativos en el host | [Propuesta] | Separados del diario: el diario es dato, el registro es diagnóstico. |

### Aislamiento dentro del proceso único

Como la recepción y la API (que sirve el front) comparten proceso (D2):

- El adaptador corre en su propio hilo de ejecución y no espera nada del núcleo.
- Una excepción en el núcleo o la web no detiene al adaptador.
- La cola interna tiene límite: si se llena, la recepción sigue escribiendo al diario y confirmando; el núcleo se pone al día leyendo el diario. **Desde H5b** no hay cola en memoria: el diario es la cola y la ingesta lo lee a su ritmo (§4), así que no hay nada que se llene.
- Si en algún momento la web pesa o falla más de lo aceptable, el adaptador más el diario se separan como un servicio propio. La frontera ya es el diario, así que no se rehace nada.

## 7. Cómo crece

| Crecimiento | Qué se agrega | Qué no cambia |
|---|---|---|
| Otro equipo | Un adaptador y su mapeo de pruebas | Núcleo, base, web |
| Otra entrada de pedidos (HL7, API) | Una entrada de pedidos | Núcleo |
| Envío al LIS | Una salida | Núcleo |
| Usuarios | Autenticación en la API y pantalla de ingreso en el front; completar el campo operador | Esquema (el campo ya existe) |
| Otros clientes (app de stock PWA, LIS) | Otro front o módulo React que consume la misma API, o una API propia del nuevo producto | Núcleo, adaptadores, diario |
| Más carga o más puestos | Separar adaptadores como servicio; PostgreSQL ya soporta la concurrencia | Contratos |
| LIS completo | Es otro producto: validación, firma, histórico, facturación. Este middleware quedaría como capa de interfaz con equipos. | Los adaptadores y el diario se reutilizan tal cual |
