# 06. Cruce y asignación

Es la parte que reemplaza la transcripción manual. La regla que gobierna todo: **el sistema asigna solo cuando no hay duda; en cualquier otro caso sugiere y espera al operador** (D11).

## 0. Implementación (desde H8, 03/12)

**Decisiones de MATI (03/12):**
- **H8 en tres partes:**
  - H8a: protocolos virtuales;
  - H8b: muestras y asignación automática;
  - H8c: sugerencias, apellido y calculadas.
- **Escenarios de 08 §2.3 que se mueven:** el 9, el 10, el 11 y el 14 pasan a H9, porque necesitan ediciones; el 21 pasa a H12.
- **Espera:** "esperando protocolo" pasa a "sin asignar" a las 2 h, configurable.
- **Criterios de LDL y del calcio corregido:** son constantes del dominio, en una sola clase.
- **Apellido que no coincide (§2.5):** cada palabra de 3 letras o más del texto extra tiene que estar en el paciente del PDF. No importan mayúsculas ni tildes, y se saltean DIL, los factores y habitaciones como `H12`.

**Cómo corre.** `CrossWorker` (`Application/Cross`) hace una vuelta cada 5 s, como servicio aparte del receptor (R11). La base es la cola: cada vuelta procesa lo pendiente. Por eso el orden de llegada no importa (R16) y un reinicio retoma solo. Las reglas puras están en `Domain` (`Protocols/`, `Cross/`), y el acceso a datos en `CrossStore` (`Persistence`).

**H8a, protocolos virtuales:** cada PDF aceptado sin procesar pasa por `ProtocolExpander` (`Domain/Protocols`), que lo convierte en un protocolo con sus determinaciones:
- simple: una determinación;
- panel: sus ítems, en el orden del catálogo;
- panel sin ítems conocidos: una sola determinación;
- administrativa: ninguna.

Una determinación que ninguna prueba del mapeo produce queda `NotDoneByThisDevice`. Un código que no está en el catálogo queda `UnknownPractice`, con un caso abierto. Además:
- **Reimpresiones (doc 05 §6):** se compara el pedido completo salvo la hora, porque no se sabe si es la hora de impresión. Si es igual, solo se registra el PDF. Si cambió, se abre un caso y el protocolo no se toca.
- **PDF rechazado:** abre un caso con sus motivos.

**H8b, muestras y asignación automática (03/12).** En cada vuelta, después de los protocolos:

1. Los mensajes que no se pudieron interpretar abren un caso.
2. Cada resultado nuevo va a su muestra, por la clave de R21. Al crear una muestra se abren sus casos:
   - **grupo inconsistente:** el mismo `OBR-3` el **mismo día** (la fecha de `OBR-7`) con otra hora u otro `PID-5`. Otro día no cuenta, porque el número de muestra puede reiniciarse (P3) [Propuesta];
   - **`PID-5` que no se puede usar solo:** sin protocolo, barra no reconocida, varios protocolos ambiguos o dilución sin factor. Más de 3 protocolos es solo un aviso.
3. Cada resultado pendiente pasa por `CrossRules.Evaluate` (`Domain/Cross`), en este orden:
   1. valor con problemas → caso;
   2. mismos bytes que otro mensaje del mismo día → retransmisión probable;
   3. código sin mapeo → sin asignar, con la sugerencia de ceros;
   4. sin ningún protocolo → espera; a las 2 h, sin asignar;
   5. varios protocolos (D26) → sin asignar, con propuesta y preselección solo si uno solo pide la prueba;
   6. apellido que no coincide con el paciente del PDF (H8c) → sin asignar `SurnameMismatch`, con el protocolo preseleccionado;
   7. variante inactiva (D22) → sin asignar;
   8. determinación no pedida → sin asignar;
   9. la determinación ya tenía resultado → se asigna igual y abre un caso `Duplicate`. Preselección (D25, D33, §6bis): la única dilución manual; si no hay, la única medida entre calculadas (la LDL directa contra la calculada); si no, ninguna. Si el caso ya estaba abierto, se suma el resultado;
   10. dilución manual sola → se asigna y queda "dilución a confirmar";
   11. calculada por el equipo que no cumple el criterio (H8c, §6bis) → se asigna y queda en revisión;
   12. si no → asignación automática (D30).

Los pasos 9, 10 y 11 dejan la determinación en revisión, así que en la hoja figura como pendiente.

**Cuándo un caso se vuelve a evaluar solo.** Si después de un "protocolo no encontrado" o de un "varios protocolos" aparece uno de esos protocolos, el sistema cierra el caso (`Superseded`) y vuelve a cruzar el resultado. Así el orden de llegada no importa (R16). Los casos que ya tocó un operador no los cambia. Un duplicado reemplaza a los otros casos abiertos de la misma determinación ("dilución a confirmar", criterio de la LDL), porque ya muestra todos los resultados.

**H8c, sugerencias, apellido y calculadas (03/12).**
- **Sugerencias (§4):** un "protocolo no encontrado" lleva los protocolos con número parecido (`ProtocolNumberSimilarity`: un dígito distinto, dos vecinos invertidos, uno de más o de menos). Van ordenados sin pesos: primero el que coincide en apellido, después el que pide la prueba y no tiene resultado, y el resto por número. Cada una con sus motivos. Nunca se aplican solas.
- **Apellido (§2.5):** `PatientNameMatcher`, con la regla de arriba. Las palabras del nombre del PDF se separan por espacio, coma o punto.
- **Calculadas (§6bis):** `CalculatedTestRules`, con los criterios como constantes [Lab]. Se miran los valores de la misma muestra, de cualquier variante. Solo se comparan en mg/dL (lípidos) y g/dL (albúmina): con otra unidad, o si falta la TG o la albúmina, el caso es "no se pudo verificar" (`CalculatedCriteriaUnverifiable`), porque las unidades del equipo no se conocen todas (P-D4) [Propuesta].
- Si la calculada llega antes que la TG o la albúmina, en otra vuelta del cruce, queda "no se pudo verificar". El operador lo resuelve en H9.

**H9a, valores, revisión, auditoría y concurrencia (03/12).** Son acciones del backend (`Application/Editing`), sin pantallas todavía: H10 las expone.

Decisiones de MATI (03/12):
- **Marca:** toda elección entre duplicados lleva la marca única, también la LDL directa elegida sobre la calculada (§7).
- **Operandos:** son constantes del código (`CalculatedOperands`), como los criterios de H8c:
  - BI ← BT y BD;
  - LDL calculada ← COL, TG y HDL;
  - colesterol no HDL ← COL y HDL;
  - calcio corregido ← CA y ALB;
  - clearance ← creatinina de 24 h, creatinina en suero y diuresis;
  - calcio iónico ← CA y proteínas totales. Las proteínas totales no tienen código en el equipo, así que hoy solo cuenta el CA.
- **"Usar en ambos" (§3, D26):** no se hace por ahora.
- **Valor tipeado:** se acepta coma o punto, pero uno solo (D21).

Acciones:
- **`ResultValueEditor`:**
  - **factor**, a uno o varios resultados, todo o nada;
  - **corrección**, que reemplaza al factor;
  - **dudoso**, que se marca o se quita;
  - **volver al original**.

  Cada una es una versión nueva en `result_value_version`; el valor recibido no cambia.
  - El factor tiene que ser mayor que 1 [Propuesta]. Con la dilución automática "desconocida" (hoy, siempre) se aplica con un aviso, y con "sí" se rechaza (§6.3).
  - Aplicar el factor a un resultado de una muestra con DIL confirma su "dilución a confirmar".
- **`ReviewActions`:**
  - **elegir en un duplicado:** si el elegido es de una muestra con DIL sin factor, se aplica el propuesto;
  - **confirmar una dilución**;
  - **aceptar un aviso de calculada:** criterio, no aplica, no verificable u operando modificado.
- **Operando modificado (§6bis):** si cambia el valor de un operando, cada calculada del mismo protocolo que depende de él y tiene resultado queda en revisión, con un caso `OperandModified`. Marcar dudoso no cuenta, porque el valor no cambia.
- **Estado de la determinación:** sale de una sola regla (`DeterminationStatus`):
  - sin resultado, pendiente;
  - con un caso abierto, o con varios resultados sin elegir, en revisión;
  - si no, recibida.
- **Concurrencia (escenario 11):** cada acción manda la versión que vio el operador. Si otro puesto cambió lo mismo antes, no se guarda nada y la acción devuelve `Conflict` (H10 responde 409).
- **Auditoría:** cada acción deja un evento en `audit_event`, con el antes y el después.

**H9b, asignación a mano, descartes y protocolos (03/12).**
- **`AssignmentActions`:**
  - **Asignar un resultado a un protocolo:** usa `CrossRules.EvaluateManual`. El operador decide, así que no se miran el apellido, la variante inactiva, la retransmisión ni el valor. Pero la determinación sale del mapeo (regla 8): se rechaza un código sin mapeo o una prueba no pedida. Los duplicados, las diluciones y los criterios se tratan igual que en el cruce. Si el resultado ya estaba asignado, la asignación anterior queda no vigente (reasignar).
  - **Asignar una muestra entera:** los que el protocolo no pide quedan en "sin asignar" con su caso, y el resultado informa cada uno. Se resuelven los casos de la muestra.
  - **Desasignar:** la asignación queda no vigente y se abre un caso `UnassignedByOperator`.
  - **Descartar un caso con motivo:** los casos de una determinación no se descartan, porque se resuelven eligiendo o aceptando.
- **Lo que decidió el operador no lo deshace el cruce:** un resultado desasignado tiene su caso abierto, y uno descartado (o de una muestra descartada) no se vuelve a cruzar.
- **`ProtocolActions`:**
  - **Crear un protocolo a mano:** con el número (único, D27), la fecha, el paciente y las prácticas, expandidas como las de un PDF. Si después llega el PDF de ese número, se abre un caso y el protocolo no se cambia.
  - **Editar el número o el paciente (escenario 10):** el original queda en `original_number`. Con un número nuevo, las asignaciones **automáticas** cuyo `PID-5` no lo trae se deshacen, y esos resultados vuelven al cruce. Los resultados que traen el número nuevo se cruzan en la vuelta siguiente (`number_set_at`). Las asignaciones manuales no se tocan, y editar el paciente no vuelve a cruzar nada.
- **Fuera por ahora:** "usar en ambos" (D26) y "unir muestras" (doc 07 §2.3), que con D24 ya no hace falta.

## 1. Piezas

| Pieza | Viene de | Clave |
|---|---|---|
| Resultado recibido | Equipo ([04](04-adaptador-bs200e.md)) | Un valor de una prueba |
| Muestra del equipo | Agrupación de resultados (R21) | `OBR-3` + `OBR-7` + `PID-5` |
| Protocolo virtual | PDF ([05](05-entrada-de-protocolos-pdf.md)) o carga manual | Número de protocolo: único, no se reinicia (D27) |
| Determinación | Protocolo | Código LIS |
| Mapeo de prueba | Configuración (R27) | Código del equipo ↔ código LIS |
| Catálogo de prácticas | Configuración ([05](05-entrada-de-protocolos-pdf.md) §5) | Práctica del PDF → determinaciones (paneles) |

## 2. Agrupación por muestra

1. Cada resultado nuevo se agrega a la muestra con la misma clave (`equipo`, `OBR-3`, `OBR-7`, `PID-5` exactos). Si no existe, se crea (R21).
2. Si llega un resultado con el mismo `OBR-3` y distinto `OBR-7` o `PID-5`, **no** se agrupa automáticamente: se crea otra muestra y se abre un caso "grupo inconsistente" que vincula ambas (R21).
3. Si `PID-5` no empieza con número, la muestra va a revisión "sin protocolo" (R20).
4. **Varias muestras con el mismo protocolo son normales** (D24, reemplaza R22): misma muestra en dos posiciones, varios tubos, repeticiones, diluciones (`DIL 1/5`), orina de 24 h. No van a revisión por eso: cada resultado se cruza por su cuenta. Si dos resultados terminan en la misma determinación, aplica §5 (R18).
5. **Aviso de posible error de tipeo** (lo que R22 cuidaba): si el texto extra de `PID-5` tiene una palabra de 3 letras o más que no coincide con el apellido o los nombres del PDF del protocolo (ignorando `DIL`, factores y habitaciones tipo `H12`), el resultado no se asigna solo y va a "sin asignar" con el protocolo propuesto y el motivo "el apellido no coincide". Las iniciales (2 letras) no se comparan. [Propuesta]

## 3. Cruce en ambos órdenes

El cruce se dispara ante dos eventos: **llega un resultado** o **llega (o se edita) un protocolo**. Es la misma evaluación en los dos casos, así que el orden no importa (R16).

```mermaid
flowchart TD
  S["Evento: resultado nuevo<br/>o protocolo nuevo / editado"] --> A{"¿Muestra en revisión?<br/>(R20, R21) o ¿apellido<br/>que no coincide?"}
  A -- sí --> X["No asignar.<br/>Queda en revisión"]
  A -- no --> B{"¿Hay exactamente un protocolo abierto<br/>con número = protocolo extraído?"}
  B -- ninguno --> W["Esperando protocolo"]
  B -- más de uno --> U["Sin asignar<br/>(ambiguo)"]
  B -- uno --> C{"¿La prueba está en el mapeo<br/>y su determinación está pedida<br/>(sola o dentro de un panel)?"}
  C -- no --> U2["Sin asignar<br/>(prueba no pedida)"]
  C -- sí --> D{"¿La determinación ya tiene<br/>otro resultado?"}
  D -- sí --> R["Revisión: duplicado (R18)"]
  D -- no --> OK["Asignación automática<br/>(revertible)"]
```

### Varios protocolos en `PID-5` (D26)

Si `PID-5` trae varios protocolos (`167604/5`), **no hay asignación automática**: el resultado va a "sin asignar" con una propuesta armada así:

| Caso | Propuesta |
|---|---|
| La determinación la pide **solo uno** de los protocolos | Ese protocolo, preseleccionado. El operador confirma con un clic. |
| La piden **los dos** | Sin preselección. El operador elige uno. Asignar a los dos requiere una acción explícita ("usar en ambos") y queda marcado [Propuesta, Q3 original]. |
| No la pide ninguno | Sin asignar, "prueba no pedida". |

Para no hacer este paso uno por uno, la pantalla permite confirmar de una vez todas las propuestas preseleccionadas de una misma muestra. Si con el uso se ve que la propuesta casi nunca se corrige, se puede configurar como automática para el caso "solo uno lo pide". La recomendación del laboratorio de alicuotar un tubo por protocolo evita todo esto cuando se cumple.

### Asignación automática

**Del código del equipo a la determinación.** El `OBX-3` se busca en el mapeo de pruebas y de ahí en el catálogo: si la determinación está pedida como práctica simple (GLU 412 **[Hecho]**: mismo código en el equipo y en el protocolo) o como ítem de un panel pedido (GOT 873 dentro del hepatograma 481 [Supuesto], Q13), la condición se cumple. Un resultado nunca se asigna por el nombre (`OBX-4`), solo por código **[Manual]**.

**Fechas.** La fecha del protocolo no forma parte de la condición: puede ser anterior al día del proceso **[Hecho]**, y el número es único (D27).


Solo cuando se cumplen **todas** las condiciones del diagrama. Queda registrada con origen "automática" y la regla que la produjo, y el operador puede deshacerla. Confirmado por el laboratorio (D30): solo en este caso.

### Esperando protocolo vs. sin asignar

Son estados distintos a propósito:

- **Esperando protocolo:** el número extraído es válido y no hay ningún protocolo con ese número todavía. Es normal si el PDF aparece después (D17). No es un error ni pide acción.
- **Sin asignar:** hay algo que el sistema no puede resolver solo (ambigüedad, prueba no pedida, número que no aparece pasado un tiempo). Pide acción.

Un resultado pasa de "esperando" a "sin asignar" si no aparece su protocolo en un tiempo configurable (propuesta inicial: 2 h). El valor exacto es una decisión del laboratorio. [Propuesta]

## 4. Sugerencias y asignación manual

Para cada resultado o muestra sin asignar, el sistema propone candidatos ordenados. **Nunca** los aplica solo.

| Señal | Ejemplo | Peso orientativo |
|---|---|---|
| Número a un dígito de distancia | `900101` vs `900001` | Alto |
| Dos dígitos contiguos invertidos | `900010` vs `900001` | Alto |
| Un dígito de más o de menos | `9000011` vs `900001` | Medio |
| Texto extra de `PID-5` coincide con apellido del PDF | `900001 PEREZ` y paciente "Pérez" | Alto (confirma) |
| La prueba recibida está pedida y sin resultado en el candidato | GLU pedida y pendiente | Medio |
| Protocolo abierto dentro de la ventana de retención | — | Requisito para sugerir. **No** se exige misma fecha: la fecha del protocolo puede ser días anterior al proceso **[Hecho]** (167541: fecha 26/11, PDF del 30/11) |
| Apellido de `PID-5` contra el campo `PACIENTE:` del PDF | `167541 LEZANO` y `LEZANO ARTURO OSCAR` | Alto (confirma). En el PDF el apellido va primero, en mayúsculas **[Hecho]** |

Los pesos son una propuesta para empezar; se ajustan con casos reales. Cada sugerencia muestra **por qué** se propone (las señales que coinciden), para que el operador no confíe a ciegas.

**Acciones del operador:**

- Asignar un resultado a una determinación de un protocolo.
- Asignar todos los resultados de una muestra a un protocolo de una vez (atajo; el sistema muestra cuáles coinciden con lo pedido y cuáles no).
- Desasignar o reasignar (crea una asignación nueva y deja la anterior como no vigente).
- Crear un protocolo a mano si el PDF no existe.
- Descartar (por ejemplo, una muestra de prueba). Queda registrado; no se borra.

## 5. Repeticiones y duplicados (R18)

**[Manual]** la interfaz del equipo no controla repeticiones; **[Pendiente]** P5 qué llega exactamente.

| Situación | Tratamiento |
|---|---|
| Llega una segunda vez la misma prueba de la misma muestra | Se conservan ambos resultados. Ninguno reemplaza al otro. Se abre caso "duplicado" (R18). |
| El operador elige cuál va a la hoja | Se marca `elegido` en esa asignación. En la hoja aparece una sola marca (D9); en pantalla se ven ambos valores y cuál se eligió. |
| Mismos bytes exactos | Es retransmisión probable, no repetición ([04](04-adaptador-bs200e.md) §4.4). Caso distinto. |

Hasta que el operador elija, la hoja muestra la determinación como **en revisión**, no un valor. Elegir automáticamente "el último" sería cómodo, pero contradice R18.

## 6. Diluciones

### 6.1 Dilución manual

| Regla | Origen |
|---|---|
| Se carga un **factor** en un campo dedicado; el sistema calcula `valor mostrado = valor recibido × factor`. No se tipea el resultado. | [Decisión] D8 |
| El factor se aplica **por resultado**, no por muestra: la dilución es de toda la muestra, pero algunas determinaciones se corren puras y otras diluidas por separado. | [Decisión] |
| La pantalla permite seleccionar varios resultados de la misma muestra y aplicarles el mismo factor en un solo paso, para no repetir trabajo. | [Propuesta] |
| Genera motivo `dilucion_manual` y la marca única en la hoja. | D7, D9 |
| Se calcula con decimal exacto y se redondea al final, con los decimales del mapeo. | R24, R25 |
| Se puede quitar el factor: queda una versión nueva sin factor, el historial conserva todo. | D6 |

**Ambigüedad a cerrar: qué significa el número.** "Dilución 1:5" en algunos laboratorios significa multiplicar por 5 (1 parte en 5 totales) y en otros "1+4". Se propone que el campo se llame **"multiplicar por"** y acepte solo el multiplicador final (por ejemplo, 5), sin notación de razón. Así no hay interpretación posible. [Propuesta]

### 6.2 Cómo llega una muestra diluida (D25)

Se carga en el equipo como **muestra nueva** con un sufijo en "Pacient", p. ej. `167541 DIL 1/5` **[Lab]**. Por eso:

1. Tiene su propio `OBR-3` y su propio `PID-5`, así que forma una **muestra del equipo aparte** (R21), del mismo protocolo (D24).
2. El lector de `PID-5` propone el factor (5) ([04](04-adaptador-bs200e.md) §4.1).
3. Cada resultado de esa muestra se cruza con su determinación, con el factor **propuesto y no aplicado**. En pantalla se ve "DIL 1/5 → ×5, confirmar".
4. Si la misma determinación ya tenía un resultado de la muestra pura, es un duplicado (§5): el caso de revisión muestra los dos y preselecciona el diluido con el factor. El operador confirma.
5. Al confirmar, el factor se aplica como en §6.1 (versión nueva, motivo `dilucion_manual`, marca en la hoja).
6. Hasta que se confirme, la determinación figura en revisión y la hoja la muestra como pendiente, para no imprimir un valor sin multiplicar.

Se propone el factor y no se aplica solo porque el sufijo se tipea a mano y un error (`DIL 1/50` en vez de `1/5`) multiplicaría mal sin que nadie lo vea. Confirmar es un clic.

### 6.3 Dilución automática del equipo (D33)

**[Lab] 01/12:** cuando una muestra supera el rango de cuantificación del reactivo, el BS-200E la diluye automáticamente y repite la prueba; mientras tanto el test queda en curso y no informa el valor final hasta terminar. **[Pendiente] P-D2:** qué transmite por la red (un resultado parcial y luego el final, uno solo con una marca, o nada hasta el final). Ninguno de los 4 mensajes observados tiene dilución.

**Regla del laboratorio:** los bioquímicos prefieren la dilución manual (`DIL 1/N`, §6.2) porque no confían en la automática; a veces no saben de antemano qué muestra la necesita y el equipo diluye solo. Por eso un resultado de dilución automática **nunca se informa como definitivo sin confirmar**.

| Lo que llega | Tratamiento [Propuesta] |
|---|---|
| Un mensaje con marca de dilución o repetición (cuando se sepa cuál es) | `dilucion_auto` = sí. Va a revisión con la marca "dilución automática del equipo"; en la hoja figura pendiente. El operador acepta el valor (queda marcado) o lo descarta a la espera de una dilución manual. |
| Dos o más resultados de la misma prueba y la misma muestra | Duplicado (§5, R18): se conservan todos, sin preseleccionar ninguno, con el aviso "posible dilución automática o repetición del equipo". Si después llega una dilución manual (`DIL 1/N`) de esa muestra, se preselecciona la manual. |
| Un solo resultado sin marca | Se trata como normal (`dilucion_auto` = desconocido). **No se puede distinguir hoy** de un valor ya diluido sin marca (K30). |
| Un valor con formato no numérico (`>`, `<`, texto) | Revisión, sin convertirlo a número. |

**Factor manual sobre un valor con dilución automática** (riesgo de doble dilución, K4):

| `dilucion_auto` | Al cargar un factor manual |
|---|---|
| sí | Se bloquea y se explica por qué. Solo se puede forzar con motivo `correccion`. |
| no | Se permite. |
| desconocido (todo, hasta resolver P-D2) | Se permite, con aviso visible: "verificar en el equipo que no haya diluido automáticamente". |

En cuanto se observe una dilución automática real (H14), se identifica qué transmite el equipo, se agregan sus bytes como mock y se completa el parser.

## 6bis. Variantes de reactivo y determinaciones calculadas

Actualizado el 30/11 con las respuestas del laboratorio (D22, D23).

### Variantes de reactivo: Biotécnica, Wiener, GT Lab (D22)

Cada variante tiene su propio código en el equipo (urea 902 y 9021; BT 1101 y 1106; PCR 761 y PCR GT LAB 7611 **[Hecho]**, [09](09-mapeo-codigos-bs200e.md)). La costumbre de "un dígito más" no siempre se cumple, así que la variante sale solo del mapeo. Las dos filas del mapeo apuntan a la misma determinación del LIS.

| Situación | Tratamiento [Propuesta] |
|---|---|
| Llega un resultado de la variante **activa** | Se cruza como cualquier prueba. En pantalla se muestra la variante (reactivo) junto al valor. |
| Llega un resultado de una variante **deshabilitada** | Se guarda y **no** se asigna solo: va a "sin asignar" con el protocolo sugerido y el aviso "variante deshabilitada". Puede ser un cambio de stock que no se actualizó en la configuración, o un error. |
| Llegan resultados de las dos variantes para la misma muestra | Duplicado: R18. Se conservan ambos y el operador elige. |
| Llega un código desconocido parecido a uno conocido (p. ej. 9022) | No se deduce nada del dígito extra: va a "sin asignar" como código sin mapeo. |

Cambiar la variante activa es configuración: queda en auditoría y no modifica resultados ya asignados.

### Determinaciones calculadas: las calcula el equipo (D23)

BI, colesterol no HDL, LDL calculada, clearance de creatinina, calcio corregido y calcio iónico llegan **del BS-200E** como pruebas aparte, cada una con su código **[Lab]** (el manual lo prevé **[Manual]**; todavía no se observó ninguna, P6 de la base). Se mapean como cualquier otra prueba. **El middleware no calcula nada.**

**Riesgo: valores calculados desactualizados.** El equipo calcula con los valores que él midió. Si después, en el middleware, se aplica un factor de dilución o una corrección a un operando (p. ej. a la BT), la BI que mandó el equipo ya no es coherente con la BT que muestra la hoja. Tratamiento [Propuesta]:

- El catálogo guarda de qué operandos depende cada calculada ([03](03-modelo-de-datos.md) `practica_item.operandos`).
- Si se edita un operando, la calculada queda en **revisión** con el aviso "operando modificado después del cálculo del equipo", y la hoja la muestra como pendiente hasta que el operador decida: dejarla, corregirla a mano con motivo `correccion` o marcarla dudosa.
- El middleware no recalcula, para no introducir una fórmula propia.

### LDL calculada y LDL medida

Regla del laboratorio **[Lab]**: la LDL calculada (con COL, TG y HDL) vale si **TG < 150** y **70 < LDL < 120** (límites excluidos). Si no se cumple alguna condición, se mide la LDL directa. El equipo **siempre** manda la calculada **[Lab]**, y en el LIS es **una sola determinación: LDL** **[Lab]**. Los códigos del equipo de la calculada y de la directa apuntan a esa misma determinación.

| Situación | Tratamiento [Propuesta] |
|---|---|
| Llega solo la calculada y se cumplen los criterios | Se asigna y se muestra rotulada "LDL (calculada)". |
| Llega solo la calculada y **no** se cumplen los criterios (TG ≥ 150, o LDL ≤ 70, o LDL ≥ 120) | Se asigna, pero la determinación queda **en revisión** con el aviso "criterio no cumplido: medir LDL directa". En la hoja figura como pendiente, no como valor. El valor sigue visible en pantalla. |
| Llega solo la medida | Se asigna, rotulada "LDL (directa)". |
| Llegan **las dos** | Se conservan ambas. Se abre un caso de revisión con la **directa preseleccionada**. El operador confirma con un clic o elige la otra. Hasta que confirme, la hoja muestra la LDL como en revisión. |
| Faltan TG o el valor para evaluar el criterio | No se evalúa. Aviso "no se pudo verificar el criterio". |

El middleware **avisa y propone; no descarta en silencio**. Los criterios son configuración (`regla_validez`), no código. Como el equipo siempre manda la calculada, cada vez que se mida la directa van a llegar las dos: es el caso normal de la tabla, no una excepción. En la hoja se imprime solo "LDL" con el valor elegido; si se eligió la calculada, en pantalla queda indicado.

### Calcio corregido

Aplica solo con albúmina < 4 **[Lab]**. Si llega con albúmina ≥ 4 en la misma muestra, se muestra con el aviso "no aplica (albúmina ≥ 4)" y queda en revisión. No se oculta. Si falta la albúmina, aviso "no se pudo verificar". Q19 confirma si el equipo lo manda siempre.

### Clearance de creatinina: depende del operador

El equipo mide la creatinina en orina de 24 h y calcula el clearance con **la diuresis y la creatinina en sangre que el operador tipea en el equipo** **[Lab]**. Consecuencias:

- El middleware recibe el clearance ya calculado y **no puede verificar** los datos tipeados, salvo que el equipo los transmita (Q19).
- Si la creatinina en sangre del mismo protocolo también llegó al middleware, se muestra al lado del clearance, para que el operador compare con lo que tipeó en el equipo. Si difieren, aviso. [Propuesta]
- Si esa creatinina en sangre se diluye o corrige en el middleware, aplica el riesgo de calculadas desactualizadas (arriba).
- La orina de 24 h llega como **otra muestra** con el mismo protocolo **[Lab]**. Con D24 eso es normal y no bloquea. Qué transmite exactamente el equipo para la orina y el clearance queda **[Pendiente]** hasta una prueba (Q19).

Queda registrado como **dependencia del operador**: la calidad del clearance depende de lo que se tipea en el equipo (K22).

## 7. Ediciones con marca

Todo lo editable en la interpretación sigue el mismo patrón: versión nueva, motivo, momento, operador opcional, original siempre visible.

| Qué se edita | Cómo | Marca en hoja |
|---|---|---|
| Valor por dilución | Factor (§6) | Sí |
| Valor por corrección | Valor nuevo + motivo `correccion` | Sí |
| Valor dudoso | Sin cambiar el valor; motivo `dudoso` | Sí |
| Repetición elegida | §5 | Sí |
| Carga manual (excepcional) | Valor tipeado + motivo `carga_manual` | Sí |
| Número de protocolo, datos del paciente | Edición del protocolo ([05](05-entrada-de-protocolos-pdf.md) §6) | No es un resultado; se registra en auditoría |
| Nombres de pruebas, unidades, decimales | Mapeo (R27) | No; cambia la presentación de todos |

**Una sola marca en la hoja (D9).** Cualquier motivo produce el mismo símbolo junto al valor. La leyenda al pie dice: "valor modificado respecto del equipo; ver detalle en el sistema". El detalle (cuál era el original, qué factor, qué motivo) se ve en pantalla.

## 8. Estado de cada determinación

```mermaid
stateDiagram-v2
  [*] --> Pendiente: protocolo creado
  Pendiente --> Recibida: asignación (auto o manual)
  Pendiente --> NoLaHaceEsteEquipo: sin mapeo para el BS-200E
  Pendiente --> SinCodigo: prueba sin código LIS en el equipo
  Recibida --> EnRevision: llega otro resultado (R18)
  EnRevision --> Recibida: operador elige
  SinCodigo --> Recibida: carga manual (excepcional)
  Recibida --> Pendiente: operador desasigna
```

En la hoja, todo lo que no sea "Recibida" se imprime con una marca mínima de pendiente (D15). El detalle de cuál de los estados es se ve en pantalla.
