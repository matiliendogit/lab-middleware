# 04. Adaptador BS-200E

Implementa el contrato de adaptador de [02](02-arquitectura-general.md) §3.1 para el BS-200E. Todo lo que dice sobre el equipo sale de la base; lo que no está en la base se marca.

## 1. Conexión

| Aspecto | Diseño | Origen |
|---|---|---|
| Rol | El middleware escucha; el equipo (su PC) se conecta como cliente. | [Hecho] |
| Puerto | Configurable por equipo; hoy 5150. | R1 |
| IP autorizadas | Lista por equipo; hoy 172.16.0.113 (y 127.0.0.1 para pruebas locales). Una conexión de otra IP se cierra en el acto y se registra. | R1, [Hecho] |
| Inactividad | Sin tiempo de espera de lectura. Se activa *keepalive* de TCP del sistema operativo solo para detectar conexiones muertas, sin cerrar por silencio (desde H4a: primera pregunta a los 5 min sin tráfico, después cada 30 s). | R2 [Propuesta para keepalive] |
| Reconexión | Se acepta una conexión nueva en cualquier momento. Si llega una nueva con otra abierta del mismo equipo, se mantiene la nueva y la vieja se cierra con motivo "reemplazada". | R3 [Propuesta] |
| Registro | Cada apertura y cierre, con motivo, en `conexion`. Desde H4a, en el registro técnico (`ILogger`). Desde H5b, además, como registros `ConnectionOpened` y `ConnectionClosed` del diario, que la ingesta lleva a `device_connection`; el receptor no toca la base. Motivos: cierre remoto, reemplazada por una conexión nueva, apagado del servicio, error, y "sin cierre registrado" para una conexión que quedó abierta por un corte del servicio (la cierra la ingesta al ver la siguiente apertura). | R3 |
| Estado | Conectado desde, último mensaje, mensajes del día. "Sin mensajes" no es falla. | R4, R36 |

**[Supuesto]** que el equipo usa una sola conexión por sesión, como se vio **[Hecho]**. Si abriera varias simultáneas, el diseño las acepta igual (cada una tiene su búfer).

## 2. Marco y diario

### 2.1 Separación de mensajes

```mermaid
stateDiagram-v2
  [*] --> FueraDeMarco
  FueraDeMarco --> EnMensaje: llega 0x0B
  FueraDeMarco --> FueraDeMarco: otro byte, se guarda como fragmento
  EnMensaje --> EnMensaje: byte ≠ 0x1C
  EnMensaje --> FinPosible: llega 0x1C
  FinPosible --> FueraDeMarco: llega 0x0D → mensaje completo
  FinPosible --> EnMensaje: otro byte (se conserva 0x1C y se sigue)
  EnMensaje --> FueraDeMarco: supera tamaño máximo → descartar y registrar
```

- Se separa por el marco, nunca por lecturas TCP (R5). Un búfer por conexión acumula bytes entre lecturas.
- Tamaño máximo de mensaje configurable (propuesta: 64 KB, más de 200 veces lo observado **[Hecho]** ~300 bytes). Protege contra un marco que nunca se cierra.
- Un `0x0B` dentro de un mensaje abierto: se registra como anomalía, se guarda lo anterior como fragmento y se empieza un mensaje nuevo. [Propuesta] No se observó.
- Bytes fuera de marco: se guardan en el diario como fragmento, sin ACK. Salen como fragmento cuando llega un `0x0B` o cuando termina cada lectura: no quedan retenidos esperando la próxima.
- Un `0x1C` seguido de `0x0B`: el `0x1C` queda dentro del mensaje y el `0x0B` se trata como un inicio dentro de un mensaje abierto (regla de arriba).
- Ningún byte se descarta: un mensaje que supera el máximo sale entero como fragmento y lo que sigue, hasta el próximo `0x0B`, se trata como fuera de marco. Al cerrarse la conexión, un mensaje sin cierre también sale como fragmento.
- Implementado en H2: `MllpFrameSplitter` (`LabMiddleware.Instruments.Bs200e/Framing`).

### 2.2 Diario

- Archivo de solo agregado por día y por equipo, en disco local del host: `{carpeta}/BS-200E/AAAA-MM-DD.jsonl`, por día **calendario** del host. La purga por jornada (H12) borra un archivo cuando todo su contenido venció, así que el diario puede durar hasta 7 h más que la interpretación (lo que el doc 03 §6 hasta sugiere).
- Cada registro: momento de llegada (reloj host, ms, con zona), id de conexión, IP y puerto remotos, tipo (mensaje o fragmento con su motivo) y bytes exactos. La longitud sale de los bytes.
- **Formato (decisión de MATI, 02/12): JSON Lines**, una línea por registro, con los bytes en base64. Se abre con cualquier editor y una línea cortada no es JSON válido.
- **Posición** de un registro = byte donde empieza su línea. Con el nombre del archivo es la clave de idempotencia de H5 (`mensaje_crudo.diario_archivo`, `diario_posicion`).
- **Línea cortada por un apagón:** al reabrir el archivo, si no termina en salto de línea se agrega uno, para que el registro siguiente no se mezcle. El lector cuenta las líneas ilegibles y no las oculta.
- Se fuerza la escritura a disco (equivalente a `fsync`) **antes** del ACK (R8, R12). En ReceptorLis 2.1 esto llevó casi todo el tiempo de respuesta (22 a 38 ms en total) **[Hecho]**: es aceptable. En la PC de desarrollo, el 02/12: ACK entre 2,6 y 7,7 ms por mensaje, con la escritura forzada incluida, salvo el primero después de arrancar el servicio (57 a 76 ms, por la compilación JIT y la primera apertura del diario).
- Si la escritura falla, **no se responde ACK** (R12), se registra el error y la conexión sigue abierta. Qué hace el equipo sin ACK es **[Pendiente]** P8.
- Implementado en H4a: `MessageJournal` y `JournalReader` (`LabMiddleware.Instruments.Bs200e/Journal`); el receptor en `Receiving/Bs200eTcpReceiver`. La carpeta va en `Bs200e:JournalFolder` de appsettings (D29); si es relativa, se toma desde la carpeta del programa.
- **Desde H5b (03/12):**
  - **ACK en el registro (decisión de MATI):** el receptor arma el ACK antes de guardar, con la hora de llegada como `MSH-7`, y lo guarda en el mismo registro (`ack`); recién después de la escritura forzada lo manda. Sigue siendo una sola escritura por mensaje, y el ACK llega a `raw_message.ack_bytes` aunque el proceso se corte justo después de mandarlo.
  - **Eventos de conexión:** registros `ConnectionOpened` y `ConnectionClosed` (con `closeReason`), sin bytes. Al detenerse, el receptor espera que cada conexión guarde lo pendiente y su cierre.
  - **Lectura desde una posición:** `JournalReader.ReadFrom(archivo, posición)` lee solo líneas completas; una línea a medio escribir queda para la próxima lectura. Los diarios anteriores, sin `ack` ni `closeReason`, se siguen leyendo.
  - La ingesta (`Ingestion/Bs200eJournalIngestion`) sigue el diario y guarda en la base; ver [02](02-arquitectura-general.md) §4.

## 3. ACK

Reglas (R9, R10, R13):

1. Solo a mensajes con `MSH-9` = `ORU^R01`. A cualquier otro tipo no se responde; se guarda y se abre un caso de revisión técnica.
2. Plantilla fija, idéntica al ejemplo del manual, con solo estos campos variables:

```
<VT>MSH|^~\&|||{MSH-3}|{MSH-4}|{ahora host AAAAMMDDhhmmss}||ACK^R01|{MSH-10}|P|2.3.1||||{MSH-16}||ASCII|||<CR>MSA|AA|{MSH-10}|Message accepted|||0|<CR><FS><CR>
```

3. Una sola escritura al socket con el marco completo.
4. El ACK enviado se guarda en `mensaje_crudo.ack_bytes`. Desde H5b viaja en el mismo registro del diario que el mensaje (§2.2).

**Qué pasa con un `ORU^R01` que no se puede interpretar** (por ejemplo, falta el `OBX`). [Propuesta]: si los bytes quedaron guardados, se responde **AA** igual y el mensaje va a revisión como "no interpretable". Motivo: el rechazo (`AE`/`AR`) dispara alarmas en el equipo **[Manual]** y no se probó **[Pendiente]**; la base pide no usarlo sin probarlo. Consecuencia: el equipo da por entregado algo que el middleware no supo leer, y solo la cola de revisión lo hace visible. Riesgo K2 en [08](08-pruebas-y-riesgos.md).

Para responder hacen falta `MSH-3`, `MSH-4`, `MSH-10` y `MSH-16`. Si el `MSH` mismo no se puede leer, no se responde (no hay con qué armar el ACK) y se registra. **[Propuesta]** Lo mismo si `MSH-10` llega vacío: el equipo no podría asociar el ACK a ningún mensaje. Si falta `MSH-3`, `MSH-4` o `MSH-16`, se devuelven vacíos (R7). No se observó ninguno de estos casos.

Implementado en H2: `MshHeader` lee esos campos (más `MSH-7` y `MSH-9`, que también van a `mensaje_crudo`) sin esperar al parser completo, y `AckBuilder` arma el ACK (`LabMiddleware.Instruments.Bs200e/Acknowledgement`).

## 4. Parseo

Se hace **después** del ACK, en el núcleo (R11).

| Paso | Regla | Origen |
|---|---|---|
| 1 | Decodificar en ISO 8859-1. | R6 |
| 2 | Separar segmentos por `<CR>`; ignorar segmento vacío final. | [Hecho] |
| 3 | Separar campos por el carácter que sigue a `MSH` (hoy `|`); componentes por `^`. | [Manual] |
| 4 | Leer campos por número; un campo ausente es vacío. No validar cantidad de separadores. | R7 |
| 5 | Leer `MSH-16` **antes** que nada: 0 paciente, 2 control, otro valor → revisión. | R14 |
| 6a | Paciente: leer `PID`, `OBR`, `OBX` según la tabla de la sección 6 de la base. | R19, R23 |
| 6b | Control: leer `OBR` según la tabla de la sección 7 de la base; va a `control_recibido`. | R15 |
| 7 | Si hay más de un `OBX`, generar un resultado por cada uno. No se observó **[Hecho]**, pero el costo es nulo. | [Propuesta] |

**Numeración de campos.** En HL7, `MSH-1` es el propio separador, así que en `MSH` el número de campo es uno más que el índice tras dividir. El resto de los segmentos se cuenta normal. Es fuente clásica de error; se cubre con las pruebas del anexo A (R38).

### 4.1 Lectura de `PID-5` (R19, R20, D25, D26)

Actualizado el 30/11. `PID-5` se conserva siempre completo y se descompone así:

```
"167604/5 PEREZ H12"     → protocolos 167604 y 167605, texto extra "PEREZ H12"
"167541 DIL 1/5"         → protocolo 167541, dilución "DIL 1/5", factor propuesto 5
"167599/600"             → protocolos 167599 y 167600
"167604/5/6"             → protocolos 167604, 167605 y 167606
"900001 xx"              → protocolo 900001, texto extra "xx"
"900001xx"               → protocolo 900001, texto extra "xx"
"PEREZ 900001"           → sin protocolo → revisión (R20)
```

| Paso | Regla | Origen |
|---|---|---|
| 1 | Quitar espacios a la izquierda. Si no empieza con dígito: sin protocolo, revisión. | R19, R20 |
| 2 | **Protocolo base** = dígitos iniciales. Puede seguir espacio, letra o `/`. | R19, **[Hecho]** en la lista de rutina |
| 3 | **Varios protocolos:** si a los dígitos les sigue `/` y más dígitos, cada sufijo **reemplaza tantos dígitos finales del número base como dígitos tenga**: `167604/5` → 167605; `167599/600` → 167600; `167609/10` → 167610. Se repite por cada barra (hasta 3 protocolos es lo habitual; con más de 3, aviso). **Es ambiguo, y va a revisión sin expandir, si:** el número obtenido no es mayor que el anterior (`167609/5` daría 167605, ¿o se quiso 167615?), el sufijo es más largo que el número base, o hay más de una lectura posible. El operador confirma. | D26, Q22 **[Lab]** |
| 4 | **Dilución:** buscar en el resto `DIL 1/N` (siempre así **[Lab]**, Q21; se toleran mayúsculas o minúsculas y espacios de más). **[Decisión] (MATI, 02/12):** los espacios son opcionales (`DIL1/5`, `dil 1 / 5`) y N tiene que ser 2 o más (`DIL 1/1` no diluye). El factor propuesto es N. Si aparece `DIL` con otra forma (`dil 1:5`, `DIL` solo, `DIL 1/0`), se marca "dilución sin factor" y va a revisión. Un apellido que empieza con DIL (`DILLON`) no cuenta. | D25 |
| 5 | Lo que queda es **texto extra** (apellido, iniciales, habitación). Se muestra y se usa como señal en el cruce. | R19, R32 |

**Ambigüedad entre `/` de protocolo y `/` de dilución.** `167604/5` (barra pegada al número) es varios protocolos; `167604 DIL 1/5` (barra después de `DIL 1`) es dilución. La regla 3 solo mira la barra pegada a los dígitos iniciales, y la regla 4 solo la que sigue a `DIL`. Un caso como `167604 1/5` sin `DIL` no es ninguno de los dos: va a revisión.

- **Dónde vive (decisión de MATI, 02/12):** en `LabMiddleware.Domain` (`Samples/ProtocolNumberParser`), no en el adaptador, porque es una convención del laboratorio y sirve para cualquier equipo. El adaptador entrega `PID-5` tal como llegó. Si varios protocolos son ambiguos, queda solo el número base. Con más de 3 protocolos se expanden igual, con aviso.
- **[Pendiente]** P2: tildes y ñ en el texto extra. No afectan los dígitos.
- Riesgo: un número pegado en el texto extra (habitación sin `H`) se tomaría como parte del protocolo. Se mitiga en el cruce: un número que no existe como protocolo no se asigna.

### 4.2 Valor (R23 a R26)

- `obx5_texto` siempre, tal como llegó.
- Si `OBX-2` = `NM`: convertir con punto decimal fijo y cultura invariante a decimal exacto (R24). Si falla la conversión: valor numérico nulo y revisión.
- Si `OBX-2` = `ST`: solo texto, sin revisión (R26). **[Pendiente]** no observado.
- Si `OBX-2` es otro valor: solo texto y revisión.
- Redondeo para mostrar: en la interpretación, no en el parseo (R25).
- Implementado en H3: `Bs200eMessageParser` (`LabMiddleware.Instruments.Bs200e/Parsing`). Lo que no entiende no lo descarta ni tira error: devuelve el resultado con sus problemas (`ParseIssue`) o el mensaje como no interpretable con su motivo, para revisión.

### 4.3 Horas (R28, R29)

- `recibido_en`: reloj host con ms.
- `MSH-7`, `OBR-7`, `OBX-14`: se guardan como texto, sin convertir. `MSH-7` y `OBR-7` además se convierten como "hora local del equipo" sin zona; `OBX-14` queda solo como texto, porque es igual a `OBR-7` (base §6). Una hora vacía queda nula (R7); una que vino y no es válida, nula y a revisión.
- Desfase = `recibido_en` − `MSH-7`, en segundos, por mensaje. El 28/11 fue ~22 s **[Hecho]**.
- Nunca se ordena ni se calcula demora mezclando relojes sin aplicar el desfase (R29). La interfaz ordena por `recibido_en`.

### 4.4 Retransmisiones

**[Pendiente]** P8 de la base: qué hace el equipo si no recibe ACK. Si reenvía, llegará un mensaje con el mismo `MSH-10`, `MSH-7` y contenido. [Propuesta]: si los bytes de un mensaje son idénticos (mismo hash) a los de otro recibido el mismo día, se marca "retransmisión probable", se guarda igual, se responde ACK y **no** se cuenta como repetición de la prueba (que es R18). El operador lo ve en revisión.

## 5. Normalización

El resultado parseado se convierte en `resultado_recibido` ([03](03-modelo-de-datos.md)) y se entrega al núcleo con los campos del contrato normalizado ([02](02-arquitectura-general.md) §3.1). El núcleo no lee HL7.

Implementado en H5b: `Ingestion/Bs200eRecordConverter` arma un `ReceivedMessage` (`Application/Ingestion`) con los bytes, el ACK, los campos del `MSH`, el estado del parseo, el desfase de reloj y, por cada resultado, la lectura de `PID-5` del dominio. Un pedazo queda como `NotApplicable`; un mensaje que no se pudo interpretar, como `Error` con su motivo. Un mensaje con bytes `0x00` también va como `Error` sin campos de texto, porque PostgreSQL no admite ese carácter en `text`; sus bytes se guardan igual.

## 6. Qué falta saber del equipo y cómo afecta al adaptador

| Pendiente de la base | Efecto en el adaptador | Mientras tanto |
|---|---|---|
| P1 `OBR-2` vacío | Ninguno (no se usa para identificar) | Se guarda |
| P2 tildes y ñ | Visual | Latin-1 (R6) |
| P3 reinicio de `MSH-10` y `OBR-3` | `OBR-3` es parte de la clave de muestra; si se reinicia en el día, R21 lo cubre porque se combina con `OBR-7` y `PID-5` | Clave compuesta |
| P4 significado de `OBR-7` | Solo como parte de la clave | Se guarda como texto |
| P5 repeticiones | Entran como mensajes nuevos; el núcleo aplica R18 | Ver [06](06-cruce-y-asignacion.md) §5 |
| P6 calculadas, ISE, `ST`, rangos, marcas | El parser no depende de valores concretos. `OBX-7` (rango) y `OBX-8` (marca) llegarán vacíos mientras no haya rangos configurados en el equipo (P-D9) | Genérico; se guardan siempre, aunque vengan vacíos |
| P7 controles | Circuito separado | — |
| P8 sin ACK, ACK tarde, rechazo | Retransmisiones; nunca se rechaza | §3, §4.4 |
| P9 volumen | Diario y cola dimensionados con holgura | Prueba de carga ([08](08-pruebas-y-riesgos.md)) |
| P-D2 dilución automática (el equipo diluye y repite solo; no se sabe qué transmite) | El receptor **no supone un resultado por prueba**: cada mensaje se guarda y se normaliza por separado, aunque repita prueba y muestra. `OBX-8`, `OBX-11` y cualquier campo no vacío inesperado se guardan como texto, sin descartarlos. Un valor no numérico o con formato raro (por ejemplo, `>` o `<`) se guarda como texto y va a revisión, no se convierte a cero | `dilucion_auto` = desconocido; ver [06](06-cruce-y-asignacion.md) §6.3 y D33 |

## 7. Trazabilidad R1 a R38

| Req | Resumen | Dónde se cumple | Estado del diseño |
|---|---|---|---|
| R1 | Puerto configurable, IP autorizadas | 04 §1 | Cubierto |
| R2 | No cerrar por inactividad | 04 §1 | Cubierto |
| R3 | Reconexión, cortes, registro | 04 §1, 03 `conexion` | Cubierto |
| R4 | Estado del enlace | 04 §1, 07 | Cubierto |
| R5 | Separar por marco | 04 §2.1 | Cubierto |
| R6 | Latin-1 | 04 §4 | Cubierto |
| R7 | Campos por número, ausentes vacíos | 04 §4 | Cubierto |
| R8 | Bytes exactos antes de responder | 04 §2.2, 03 `mensaje_crudo` | Cubierto |
| R9 | ACK idéntico al manual | 04 §3 | Cubierto |
| R10 | Responder solo `ORU^R01` | 04 §3 | Cubierto |
| R11 | ACK antes de tareas lentas | 02 §4, 04 §3 | Cubierto |
| R12 | No confirmar sin bytes guardados | 04 §2.2 | Cubierto |
| R13 | ACK en una escritura | 04 §3 | Cubierto |
| R14 | Distinguir por `MSH-16` primero | 04 §4 paso 5 | Cubierto |
| R15 | Controles separados | 03 `control_recibido`, 07 | Cubierto |
| R16 | Sin orden de llegada | 06 §3 | Cubierto |
| R17 | Sin completitud supuesta; sin código a mano | 06 §3 y §8, 07 | Cubierto. Hoy todas las pruebas tienen código; la carga manual queda como recurso excepcional |
| R18 | Duplicados: conservar ambos y revisar | 06 §5 | Cubierto |
| R19 | Protocolo desde `PID-5` | 04 §4.1 | Cubierto, ampliado con varios protocolos (D26) y dilución (D25) |
| R20 | `PID-5` sin número → revisión | 04 §4.1, 06 | Cubierto |
| R21 | Agrupar por `OBR-3` + `OBR-7` + `PID-5` | 06 §2 | Cubierto |
| R22 | Mismo protocolo en dos muestras del día → revisión | 06 §2 | **Reemplazado por D24** (decisión del usuario): varias muestras del mismo protocolo son normales y no bloquean; se conserva un aviso si el texto extra contradice al paciente |
| R23 | Valor como texto y número | 04 §4.2 | Cubierto |
| R24 | Decimal exacto, cultura invariante | 04 §4.2 | Cubierto |
| R25 | Decimales configurables; ver transmitido | 03 `mapeo_prueba`, 07 | Cubierto; redondeo **[Pendiente]** |
| R26 | Aceptar `ST` | 04 §4.2 | Cubierto, no probado |
| R27 | Tabla por prueba | 03 `mapeo_prueba` | Cubierto; datos LIS **[Pendiente]** |
| R28 | Tres horas y desfase | 04 §4.3 | Cubierto |
| R29 | No mezclar relojes | 04 §4.3 | Cubierto |
| R30 | Agrupar por muestra y estado por prueba pedida | 06, 07 | Cubierto |
| R31 | Marca urgente | 07 | Cubierto |
| R32 | Protocolo junto al texto completo | 07 | Cubierto |
| R33 | Redondeado, transmitido, unidad, marca | 07 | Cubierto |
| R34 | Cola de revisión | 06 §4, 07 §2.3 | Cubierto |
| R35 | Controles aparte | 07 | Cubierto |
| R36 | Estado de la conexión | 07 | Cubierto |
| R37 | No editar ni borrar mensajes; correcciones aparte con quién y cuándo | 03 §1, §5 | **Parcial:** "quién" queda opcional por D12 |
| R38 | Pruebas con bytes reales | 08 | Cubierto |
