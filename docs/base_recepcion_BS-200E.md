# Recepción de resultados del BS-200E: base técnica

Versión 1, 29/11/2026. La fuente principal es la prueba del 28/11/2026 con el receptor 2.1.

Este documento describe cómo envía los resultados el analizador BS-200E y qué tiene que cumplir un programa que los reciba y los muestre. No propone arquitectura ni pantallas.

**Origen de cada afirmación:**

| Marca | Significado |
|---|---|
| **[Hecho]** | Se vio en los registros del receptor o en las pantallas del equipo. |
| **[Manual]** | Lo dice el *Host Interface Manual* V6.0 (2011-05). No siempre se verificó en el equipo. |
| **[Lab]** | Lo confirmó el laboratorio. |
| **[Req]** | Requisito para el programa, derivado de lo anterior. |
| **[Pendiente]** | Todavía no se observó. No hay que suponerlo. |

**Datos de pacientes:** los protocolos se reemplazaron por números ficticios (`900001`, `900002`) y las iniciales por `xx`. Los valores de los resultados son los reales. Los reemplazos tienen la misma longitud, así que los tamaños en bytes no cambian.

---

## 1. Resumen

- **La prueba salió bien.** Se procesaron dos muestras de suero juntas y una estaba marcada como urgente (ESTA). El equipo mandó 4 resultados y el receptor 2.1 respondió los 4 con el ACK del ejemplo del manual, entre 22 y 38 ms después de recibir cada uno. No hubo cortes ni avisos. **[Hecho]**
- **Un mensaje por prueba.** El equipo manda cada resultado apenas termina la prueba, intercalando muestras. Espera el ACK de cada mensaje antes de mandar el siguiente. **[Hecho]**
- **Solo transmite las pruebas con código LIS.** Dos de las tres pruebas de la muestra 13 no se transmitieron porque no tienen código. **[Hecho] [Lab]**
- **El valor llega con 6 decimales.** La pantalla del equipo lo muestra redondeado. **[Hecho]**
- **En la rutina, el protocolo se tipea solo en el campo "Pacient"** (`PID-5`), a veces seguido de iniciales, apellido o habitación. **[Lab]**
- **Para el programa**, los puntos centrales son:
  - confirmar rápido y con el formato exacto;
  - guardar los bytes antes de confirmar;
  - agrupar por muestra sin suponer orden ni completitud;
  - separar el protocolo del texto extra;
  - mandar a revisión humana todo lo dudoso.

## 2. La prueba del 28/11/2026

### 2.1 Condiciones

| | |
|---|---|
| Receptor | ReceptorLis 2.1.0 (.NET Framework 4.8) en LABO-05, con Windows 10. IP 172.16.0.187, puerto TCP 5150. Solo acepta conexiones de 172.16.0.113 y 127.0.0.1. |
| Equipo | BS-200E con software operativo 01.00.12, en PC-GEMATEC (Windows 7). IP 172.16.0.113. |
| Pestaña LIS del equipo | **[Lab]** "Enviar result tras cada muestra" marcado, modo bidireccional apagado, IP de LABO-05 y puerto 5150. |
| Relojes | El reloj de LABO-05 se sincronizó ese día. **[Hecho]** El de la PC del equipo iba **22 s atrasado** respecto de LABO-05 (±1 s), según la comparación de `MSH-7` con la hora de llegada. |
| Control previo | **[Hecho]** A las 20:23:12, el simulador del receptor mandó 6 mensajes ficticios y recibió 6 ACK idénticos al del manual. |

### 2.2 Muestras

| Nº en el equipo | Posición | Urgente (ESTA) | Pruebas pedidas | Pruebas con código LIS |
|---|---|---|---|---|
| 12 | 1 | No | GLU, GOT, GPT | las tres |
| 13 | 2 | Sí | GLU, BT W, UREA W | solo GLU **[Lab]** |

Para esta prueba, el protocolo se tipeó en los campos "Pacient" y "Cód bar". En la muestra 12 se agregaron las iniciales del paciente.

### 2.3 Cronología

Todas las horas son de LABO-05, salvo la columna `MSH-7`, que es del reloj del equipo.

| Hora de llegada | `MSH-7` | `MSH-10` | Muestra | Prueba (código) | Valor (`OBX-5`) | Unidad | Llegada → ACK |
|---|---|---|---|---|---|---|---|
| 20:47:26.026 | 20:47:04 | 1 | 12 | GOT (873) | 32.643943 | U/L | 38 ms |
| 20:47:43.983 | 20:47:22 | 2 | 13 (urgente) | GLU (412) | 0.874951 | g/L | 38 ms |
| 20:47:44.022 | 20:47:22 | 3 | 12 | GPT (874) | 30.647384 | U/L | 22 ms |
| 20:48:38.000 | 20:48:16 | 4 | 12 | GLU (412) | 0.831510 | g/L | 27 ms |

- **[Hecho]** El equipo abrió la conexión a las 20:26:38. Durante 21 minutos no pasó ningún byte, hasta el primer resultado.
- **[Hecho]** El mensaje 3 llegó **1 ms después** de que salió el ACK del mensaje 2 y tiene la misma hora de generación (`MSH-7` 20:47:22). El equipo ya lo tenía listo y esperó la confirmación del anterior para mandarlo.
- **[Hecho]** La columna "Llegada → ACK" va desde que se leyó el mensaje hasta que salió el ACK. Casi todo ese tiempo es la escritura de los bytes en disco, que se fuerza antes de responder. La cifra en "ms" que anota el registro legible empieza a contar después de esa escritura: va de 0.1 a 4.4 ms.
- **[Hecho]** A las 21:02:24, según el reloj del equipo, la pantalla mostraba "Espera" y las seis pruebas finalizadas. Las dos pruebas que no llegaron no tienen código, así que no se esperaba ningún otro mensaje. **[Lab]**

### 2.4 Mensaje contra pantalla

| Muestra | Prueba | Valor transmitido | Pantalla del equipo |
|---|---|---|---|
| 12 | GLU | 0.831510 | 0.83 |
| 12 | GOT | 32.643943 | 33 |
| 12 | GPT | 30.647384 | 31 |
| 13 | GLU | 0.874951 | 0.87 |
| 13 | BT W | no se transmite (sin código) | 0.28 |
| 13 | UREA W | no se transmite (sin código) | 0.31 |

**[Hecho]** El valor transmitido coincide con el de la pantalla, que lo muestra redondeado a los decimales configurados para cada prueba.

## 3. Conexión

- **[Hecho]** El equipo es el cliente TCP y el receptor escucha. Hay una sola conexión por sesión.
- **[Hecho]** La conexión queda abierta sin tráfico mientras no hay resultados: en la prueba fueron 21 minutos. No se vieron mensajes de "latido" ni de prueba de conexión.

| N.º | Requisito |
|---|---|
| R1 | Escuchar en un puerto configurable (hoy 5150) y aceptar solo las IP autorizadas. |
| R2 | No cerrar la conexión por inactividad. Una conexión sin tráfico durante mucho tiempo es normal. |
| R3 | Aceptar que el equipo se reconecte en cualquier momento, con una conexión nueva, y que una conexión se corte sin aviso. Registrar cada apertura y cada cierre con su motivo. |
| R4 | Mostrar el estado del enlace: conectado desde cuándo y hora del último mensaje. Como la inactividad es normal, "sin mensajes" no indica por sí solo una falla. |

## 4. Bytes y marco

- **[Hecho]** Cada mensaje tiene esta forma:
  - `<VT>` (`0x0B`) al principio;
  - los segmentos, cada uno terminado en `<CR>` (`0x0D`), incluido el último;
  - `<FS>` (`0x1C`) y `<CR>` al final.
- **[Hecho]** No hay `<LF>` (`0x0A`).
- **[Hecho]** Un mensaje de paciente tiene cuatro segmentos: `MSH`, `PID`, `OBR` y `OBX`. Trae un solo `OBX`, o sea, una sola prueba.
- **[Hecho]** En los 4 mensajes, la cantidad de separadores `|` por segmento fue fija: `MSH` 20, `PID` 31, `OBR` 48 y `OBX` 18.
- **[Hecho]** Solo aparecieron caracteres ASCII imprimibles. **[Manual]** La codificación es ISO 8859-1. Las tildes y la ñ en los nombres siguen **[Pendiente]**.
- **[Hecho]** Cada mensaje llegó en una sola lectura de TCP, de 297, 289, 297 y 295 bytes.

| N.º | Requisito |
|---|---|
| R5 | Separar los mensajes por el marco (`<VT>` … `<FS><CR>`), no por las lecturas de TCP. Un mensaje puede llegar partido y pueden llegar varios juntos. Que en la prueba no pasara no garantiza que nunca pase. |
| R6 | Decodificar en ISO 8859-1 (Latin-1). |
| R7 | Leer cada campo por su número. Si falta un campo, tomarlo como vacío. No validar la cantidad total de separadores. |
| R8 | Guardar los bytes exactos de cada mensaje, sin modificarlos, **antes** de responder. |

## 5. Confirmación (ACK)

**[Manual] [Hecho]** El ACK copia el ejemplo del manual, carácter por carácter. Este fue el que se envió para el mensaje 1:

```
<VT>MSH|^~\&|||Mindray|BS-200E|20261128204726||ACK^R01|1|P|2.3.1||||0||ASCII|||<CR>
MSA|AA|1|Message accepted|||0|<CR>
<FS><CR>
```

| Campo del ACK | Contenido |
|---|---|
| `MSH-5` y `MSH-6` | `MSH-3` y `MSH-4` del mensaje recibido (`Mindray`, `BS-200E`) |
| `MSH-7` | Hora actual del receptor |
| `MSH-10` y `MSA-2` | `MSH-10` del mensaje recibido |
| `MSH-16` | `MSH-16` del mensaje recibido (0 paciente, 2 control) |
| Todo lo demás | Fijo, igual al ejemplo del manual, incluidos los separadores del final |

- **[Hecho]** Con este ACK, el equipo mandó los 4 mensajes sin problemas, incluido un segundo mensaje que tenía en cola.
- **[Manual]** El ACK puede rechazar un mensaje (`MSA-1` = `AE` o `AR`, con un código en `MSA-6`), y el equipo "dispara alarmas". **[Pendiente]** No se probó. No se usa en la rutina sin probarlo antes.
- **[Pendiente]** El manual V6.0 no dice cuánto espera el equipo el ACK antes de darlo por perdido, ni qué hace en ese caso. Las pruebas usaron 5 s como criterio.

| N.º | Requisito |
|---|---|
| R9 | El ACK tiene que ser idéntico al ejemplo del manual, salvo los campos de la tabla. Sin variantes ni "mejoras". |
| R10 | Responder solo a mensajes `ORU^R01`. |
| R11 | Mandar el ACK antes de cualquier tarea lenta: base de datos, interfaz o registro legible. En la prueba se respondió en menos de 40 ms. Que la interfaz quede pausada o la base de datos ocupada no puede demorarlo. |
| R12 | No confirmar nunca un mensaje cuyos bytes no quedaron guardados (ver R8). |
| R13 | Mandar el ACK completo, con su marco, en una sola escritura. |

## 6. Mensaje de resultado de paciente (`MSH-16` = 0)

Estructura del mensaje de paciente:

(Ejemplo fuera del repositorio: es el mensaje 1 del anexo A, en `datos-locales/`. La tabla siguiente describe cada campo con los valores observados.)

| Campo | En la prueba | Qué es | Origen |
|---|---|---|---|
| `MSH-3` / `MSH-4` | `Mindray` / `BS-200E` | Fabricante y modelo | [Hecho] |
| `MSH-7` | `20261128204704` | Momento en que el equipo generó el mensaje, con su reloj y sin milisegundos | [Hecho] |
| `MSH-9` | `ORU^R01` | Mensaje de resultado | [Hecho] [Manual] |
| `MSH-10` | 1, 2, 3, 4 | Número de mensaje. Empezó en 1 en esta conexión y subió de a uno. [Pendiente] si se reinicia con cada conexión o al abrir el programa del equipo. | [Hecho] |
| `MSH-16` | `0` | 0 paciente, 2 control. La calibración no se transmite en este modelo [Manual]. | [Hecho] [Manual] |
| `PID-1` | 1, 2, 3, 4 | Igual a `MSH-10` en los 4 mensajes y en los ejemplos del manual. **No identifica al paciente.** | [Hecho] |
| `PID-5` | `900001 xx` | Lo tipeado en "Pacient". En la rutina: protocolo y, a veces, texto extra. | [Hecho] [Lab] |
| `PID-2` a `PID-4`, `PID-6` a `PID-9` | vacíos | Según el manual: admisión, historia clínica, cama, zona, nacimiento, sexo y grupo sanguíneo. Vacíos en todo lo observado. | [Manual] |
| `OBR-1` | `1` | Siempre 1 | [Hecho] |
| `OBR-2` | `900001 xx` | Lo tipeado en "Cód bar". En la rutina queda vacío o con otra cosa [Lab]. [Pendiente] qué llega cuando está vacío. | [Hecho] |
| `OBR-3` | 12, 13 | Número de muestra en el equipo ("Nº"). [Pendiente] cuándo se reinicia. | [Hecho] |
| `OBR-5` | `N`, `Y` | Urgente (ESTA): Y sí, N no | [Hecho] [Manual] |
| `OBR-7` | `20261128202740` | Igual en todas las pruebas de una misma muestra, unos 20 minutos antes del resultado. El manual lo llama "testing date/time". [Pendiente] qué momento exacto marca. | [Hecho] [Manual] |
| `OBR-15` | `Suero` | Tipo de muestra | [Hecho] [Manual] |
| `OBX-1` | `1` | Siempre 1 | [Hecho] |
| `OBX-2` | `NM` | Numérico. El manual prevé `ST` para pruebas cualitativas. | [Hecho] [Manual] |
| `OBX-3` | `873` | Código cargado en "Cód en LIS" | [Hecho] [Manual] |
| `OBX-4` | `GOT` | Nombre corto de la prueba. El manual dice que no se use en la lógica. | [Hecho] [Manual] |
| `OBX-5` | `32.643943` | Resultado: 6 decimales y punto decimal | [Hecho] |
| `OBX-6` | `U/L` | Unidad configurada en el equipo | [Hecho] |
| `OBX-7` | `-` | Rango de referencia (`-` = sin rango cargado) | [Hecho] |
| `OBX-8` | `Normal` | Marca del resultado. Las marcas se definen en el diccionario del equipo. | [Hecho] [Manual] |
| `OBX-11` | `F` | Resultado final | [Hecho] [Manual] |
| `OBX-13` | igual a `OBX-5` | "Resultado original" según el manual. Igual a `OBX-5` en los 4 mensajes. | [Hecho] [Manual] |
| `OBX-14` | igual a `OBR-7` | Igual a `OBR-7` en los 4 mensajes | [Hecho] |

Otros campos del manual estuvieron siempre vacíos: `OBR-13` diagnóstico, `OBR-16` remitente, `OBR-18` hemólisis, ictericia o lipemia, `OBR-20` médico, `OBR-21` servicio y `OBX-16` operador. **[Manual]**

## 7. Mensaje de control de calidad (`MSH-16` = 2)

**[Hecho]** No hubo controles en esta prueba. Se observó uno solo, el 5/11 (albúmina):

```
MSH|^~\&|Mindray|BS-200E|||20261105074413||ORU^R01|1|P|2.3.1||||2||ASCII|||<CR>
OBR|1|86|ALB|Mindray^BS-200E||20261105072638|||||||QUIANTINORM|16M170|20270427000000||M|2.580000|0.130000|2.712779|g/dL|||||||||||||||||||||||||||<CR>
```

Solo trae `MSH` y `OBR`, sin `PID` ni `OBX`. Los campos cambian de significado respecto del mensaje de paciente:

| Campo | Contenido |
|---|---|
| `OBR-2` | Código de la prueba (86) |
| `OBR-3` | Nombre de la prueba |
| `OBR-6` | Fecha y hora del control |
| `OBR-13` | Nombre del control |
| `OBR-14` | Lote |
| `OBR-15` | Vencimiento |
| `OBR-17` | Nivel |
| `OBR-18` | Media |
| `OBR-19` | Desvío estándar |
| `OBR-20` | Resultado |
| `OBR-21` | Unidad |

| N.º | Requisito |
|---|---|
| R14 | Distinguir pacientes y controles por `MSH-16` antes de leer cualquier otro campo, porque los mismos números de campo significan cosas distintas. |
| R15 | Llevar los controles por un circuito separado, que nunca se mezcle con los resultados de pacientes. |

## 8. Qué manda el equipo y en qué orden

- **[Hecho] [Lab]** Solo transmite las pruebas que tienen código en "Cód en LIS". BT W y UREA W no tienen código y no se transmitieron, aunque terminaron.
- **[Hecho]** Códigos vistos hasta ahora:

  | Prueba | Código |
  |---|---|
  | GLU | 412 |
  | GOT | 873 |
  | GPT | 874 |
  | MG | 653 |
  | ALB | 86 |

  **[Pendiente]** La lista completa está en `ItemID.ini`.
- **[Hecho]** Manda **un mensaje por prueba**, en el orden en que terminan, intercalando muestras. No espera a que termine la muestra, aunque la opción se llame "Enviar result tras cada muestra" y esté marcada. **[Lab]**
- **[Hecho]** La GLU de la muestra 13 (urgente) llegó antes que la GLU de la 12. Con una sola prueba no se puede saber si fue por la prioridad.
- **[Manual]** La interfaz del equipo no controla repeticiones. **[Pendiente]** Qué llega cuando se repite una prueba: un mensaje nuevo, y con qué cambios en `OBR-7` y `OBX-14`.
- **[Manual]** Las pruebas calculadas se transmiten como pruebas aparte, con su propio código (ejemplo `calctest1` del manual). **[Pendiente]** No se observaron. Las pruebas ISE tampoco.

| N.º | Requisito |
|---|---|
| R16 | No suponer ningún orden de llegada: ni por muestra, ni por prueba, ni por prioridad. |
| R17 | No suponer que llegan todas las pruebas de una muestra. Una muestra está completa solo cuando se compara con lo pedido. Las pruebas sin código nunca llegan y se tienen que cargar a mano. |
| R18 | Si llega dos veces la misma prueba de la misma muestra, conservar ambos resultados y mandarlos a revisión. Nunca reemplazar uno por otro. |

## 9. Cómo identificar la muestra

- **[Lab]** En la rutina, el protocolo se tipea **solo en "Pacient"** (`PID-5`). A veces lo siguen las iniciales, el apellido o la habitación de internación. Ese texto es opcional: lo que importa es el número de protocolo.
- **[Hecho]** En la lista de rutina del equipo del 28/11 hay tres formas distintas:
  - número, espacio y apellido;
  - número y apellido sin espacio;
  - número, apellido y habitación (una `H` seguida del número).
- **[Hecho]** En esa misma lista hay **dos muestras distintas con el mismo número de protocolo** y apellidos distintos. Puede ser un error de tipeo, pero no se verificó.
- **[Hecho]** En los mensajes de una misma muestra se repiten `OBR-3`, `OBR-7` y `PID-5`.

| N.º | Requisito |
|---|---|
| R19 | Tomar el protocolo de `PID-5`. Extraer los dígitos del principio, haya o no un espacio después, y conservar siempre el texto completo tal como llegó. |
| R20 | Si `PID-5` no empieza con un número, mandar la muestra a revisión. |
| R21 | Agrupar los mensajes de una muestra por `OBR-3`, `OBR-7` y `PID-5` juntos. Si alguno no coincide, no agrupar automáticamente. |
| R22 | Si en el mismo día aparecen dos muestras distintas (distinto `OBR-3`) con el mismo número de protocolo, mandar las dos a revisión. |

## 10. Valores, unidades y decimales

- **[Hecho]** `OBX-5` trae 6 decimales con **punto** decimal. La pantalla del equipo muestra el valor redondeado según la prueba: GOT sin decimales, GLU con dos.
- **[Hecho]** Las unidades son las configuradas en el equipo: GLU en g/L, GOT y GPT en U/L.
- **[Manual]** `OBX-2` = `ST` indica un resultado de texto (negativo, positivo, etc.). **[Pendiente]** No se observó ninguno.

| N.º | Requisito |
|---|---|
| R23 | Guardar el valor como texto, tal como llegó, y además su conversión numérica. |
| R24 | Convertir el número con punto decimal fijo, sin depender de la configuración regional de Windows. En español de Argentina la coma es el separador decimal, y leer `32.643943` con esa configuración da un número 1.000.000 de veces mayor. Usar un tipo decimal exacto, no de coma flotante. |
| R25 | Configurar los decimales que se muestran para cada prueba, y mostrar el valor transmitido a pedido. **[Pendiente]** Qué método de redondeo usan el equipo y el LIS (los valores observados no permiten distinguirlo). |
| R26 | Aceptar resultados no numéricos cuando `OBX-2` = `ST`. |
| R27 | Llevar una tabla por prueba: código del equipo, código en el LIS, unidad y decimales. **[Pendiente]** Si el LIS usa las mismas unidades que el equipo (por ejemplo, GLU en g/L). |

## 11. Horas y relojes

- **[Hecho]** Cada mensaje trae dos horas del reloj de la PC del equipo:
  - `MSH-7`: cuándo se generó el mensaje;
  - `OBR-7` (igual a `OBX-14`): igual para todas las pruebas de la muestra.
- **[Hecho]** El receptor agrega una tercera: la hora de llegada, con milisegundos y en el reloj de su PC.
- **[Hecho]** El reloj del equipo y el de la PC receptora difieren, y la diferencia cambia con el tiempo: el 28/11 el equipo iba 22 s atrasado.

| N.º | Requisito |
|---|---|
| R28 | Guardar las tres horas sin convertirlas, indicando el reloj de cada una, y registrar la diferencia entre relojes en cada mensaje. |
| R29 | No calcular demoras ni ordenar eventos mezclando horas de relojes distintos sin aplicar esa diferencia. |

## 12. Requisitos para mostrar los resultados

Se desprenden de lo anterior. No son un diseño de pantallas.

| N.º | Requisito |
|---|---|
| R30 | Mostrar los resultados agrupados por muestra. Para cada prueba pedida, indicar si se recibió, si no se transmite (no tiene código) o si está pendiente. |
| R31 | Mostrar la marca de urgente (`OBR-5`). |
| R32 | Mostrar el protocolo extraído junto al texto completo de `PID-5`. |
| R33 | Mostrar el valor redondeado según la configuración, y permitir ver el valor transmitido, la unidad y la marca (`OBX-8`). |
| R34 | Mostrar aparte, en una cola de revisión: muestras sin protocolo, protocolos repetidos, grupos que no coinciden y resultados duplicados. |
| R35 | Mostrar los controles de calidad aparte de los pacientes. |
| R36 | Mostrar el estado de la conexión con el equipo (ver R4). |
| R37 | No permitir que nadie edite ni borre un mensaje recibido. Cualquier corrección se registra aparte, con quién y cuándo. |

## 13. Pendientes

Ninguno de estos puntos se observó todavía:

1. Qué llega en `OBR-2` cuando "Cód bar" está vacío, que es el caso de la rutina.
2. Tildes y ñ en `PID-5`: codificación real.
3. Cuándo se reinician `MSH-10` y `OBR-3`.
4. Qué marca exactamente `OBR-7`.
5. Repeticiones de una prueba: qué llega y con qué cambios.
6. Pruebas calculadas, ISE, cualitativas (`ST`), rangos de referencia cargados y marcas distintas de "Normal".
7. Controles de calidad: solo se vio un mensaje.
8. Qué hace el equipo si no recibe el ACK, si le llega tarde o si recibe un rechazo (`AE`/`AR`).
9. Comportamiento con volumen de rutina: muchas muestras y sesiones largas. Esta prueba fue una sola sesión, con 4 mensajes.
10. Método de redondeo, y unidades y decimales en el LIS.
11. Lista completa de códigos (`ItemID.ini`).

## 14. El simulador no reproduce el formato real

**[Hecho]** El simulador del receptor 2.1 genera mensajes que no son idénticos a los del equipo:

| Segmento | Separadores en el equipo | Separadores en el simulador | Consecuencia |
|---|---|---|---|
| `PID` | 31 | 30 | — |
| `OBR` | 48 | 46 | El tipo de muestra queda en `OBR-14`, no en `OBR-15` |
| `OBX` | 18 | 17 | — |

Al receptor no lo afecta, porque solo lee campos del `MSH`. Al programa nuevo sí lo afectaría, porque lee campos por posición.

| N.º | Requisito |
|---|---|
| R38 | Las pruebas del programa nuevo se hacen con los bytes reales del equipo, anonimizados (anexo A). No con los del simulador, hasta que se corrija. |

---

## Anexo A: los cuatro mensajes del 28/11, anonimizados

**Fuera del repositorio.** Por decisión de MATI (30/11/2026), los mensajes reales no se suben a git, aunque estén anonimizados. Están en `datos-locales/base_anexoA_mensajes.md` (texto) y `datos-locales/bs200e/anexoA_mensaje1..4.bin` (bytes). Tamaños: 297, 289, 297 y 295 bytes. Estructura: ver §4 y §6, y `tests/mocks/README.md`.

## Anexo B: los ACK que se enviaron

Se muestran sin el marco: cada uno va entre `<VT>` y `<FS><CR>`.

```
MSH|^~\&|||Mindray|BS-200E|20261128204726||ACK^R01|1|P|2.3.1||||0||ASCII|||<CR>MSA|AA|1|Message accepted|||0|<CR>
MSH|^~\&|||Mindray|BS-200E|20261128204744||ACK^R01|2|P|2.3.1||||0||ASCII|||<CR>MSA|AA|2|Message accepted|||0|<CR>
MSH|^~\&|||Mindray|BS-200E|20261128204744||ACK^R01|3|P|2.3.1||||0||ASCII|||<CR>MSA|AA|3|Message accepted|||0|<CR>
MSH|^~\&|||Mindray|BS-200E|20261128204838||ACK^R01|4|P|2.3.1||||0||ASCII|||<CR>MSA|AA|4|Message accepted|||0|<CR>
```

## Fuentes

- Registros del receptor 2.1 del 28/11/2026: `legible_20261128.txt` y `crudo_20261128_172.16.0.113.bin`, en la carpeta ReceptorLis / Prueba 28.11 / registros de Drive.
- Capturas de pantalla del equipo del 28/11/2026: "Solicit muestr" de las muestras 12 y 13, y "Resultados".
- Mensaje de control de calidad del 5/11/2026: `legible_20261105.txt`.
- *Host Interface Manual* BS-120/130/180/190/200/220/200E/220E/330/350/330E/350E, V6.0 (2011-05).
- Respuestas del laboratorio del 29/11/2026: códigos faltantes, configuración LIS, uso del campo "Pacient" y texto extra.
