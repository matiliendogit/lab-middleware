# 09. Mapeo de códigos del BS-200E

Versión 1, 30/11/2026. Fuente: `practicas_bs200e.pdf`, enviado por el laboratorio ese día. Son **tres capturas** de la pantalla *Config → Sistem → LIS → Correspondencia de test* del equipo. El PDF no tiene texto: los códigos se transcribieron de las imágenes, ampliadas para leerlos. Antes de cargarlos en el sistema, conviene verificarlos contra el equipo o contra `ItemID.ini` (Q23).

Regla de este documento: **solo se afirma lo que está escrito en la pantalla** o lo que dijo el laboratorio. Lo que se deduce de un nombre se marca **[Supuesto]**.

**Regla general del laboratorio (30/11):** en el equipo se carga el mismo código que la práctica tiene en el LIS, salvo que ya lo use otra determinación **[Lab]**. Por eso, para las pruebas que no aparecen en ningún protocolo de ejemplo, la práctica del LIS se registra como **igual al código del equipo, sin verificar**. Se confirma la primera vez que aparezca en un protocolo real: si el código del PDF coincide, se marca verificado; si no, el resultado queda en "sin asignar" y se corrige el catálogo.

## 1. Lista transcripta

46 pruebas, en el orden de la pantalla. Las capturas 2 y 3 se superponen (de FAL W a Col-No-HDL). **La lista está completa**: las 3 capturas tienen todas las determinaciones y cálculos **[Lab]** (Q23).

| # | Nombre en el equipo | Cód en LIS | Variante de reactivo | Tipo | Determinación del LIS a la que va |
|---|---|---|---|---|---|
| 1 | GLU | 412 | base | medida | 412 GLUCOSA **[Hecho]** (mismo código en el protocolo) |
| 2 | UREA | 902 | base | medida | 902 UREA **[Hecho]** |
| 3 | CREA | 192 | base | medida | 192 CREATININA **[Hecho]** |
| 4 | AC. URICO | 904 | base | medida | **905** según MATI ("creo") **[Lab, sin verificar]**. Difiere del código del equipo (904), posiblemente porque 904 choca con otra práctica |
| 5 | PRO T | 763 | base | medida | 763 por la regla general **[Supuesto, sin verificar]** |
| 6 | ALB | **015** | base | medida | 015 por la regla general **[Supuesto, sin verificar]**. Ver §3.1 |
| 7 | GOT | 873 | base | medida | ítem GOT del hepatograma 481 **[Lab]** |
| 8 | GPT | 874 | base | medida | ítem GPT del hepatograma 481 **[Lab]** |
| 9 | GGT | 420 | base | medida | 420 GGT **[Hecho]** |
| 10 | FAL | 357 | base | medida | ítem FAL del hepatograma 481 **[Lab]** |
| 11 | CPK | 190 | base | medida | 190 según MATI ("creo") **[Lab, sin verificar]** |
| 12 | LDH | 594 | base | medida | 594 por la regla general **[Supuesto, sin verificar]** |
| 13 | AMI | **022** | base | medida | 022 por la regla general **[Supuesto, sin verificar]** |
| 14 | COL | 174 | base | medida | 174 COLESTEROL **[Hecho]** |
| 15 | TG | 876 | base | medida | 876 TRIGLICERIDOS **[Hecho]** |
| 16 | CA | 133 | base | medida | 133 por la regla general **[Supuesto, sin verificar]** |
| 17 | FOS | 362 | base | medida | 362 por la regla general **[Supuesto, sin verificar]** |
| 18 | PCR | 761 | base | medida | 761 por la regla general **[Supuesto, sin verificar]** |
| 19 | MG | 653 | base | medida | 653 por la regla general **[Supuesto, sin verificar]** (código igual al de la base **[Hecho]**) |
| 20 | HDL | 1035 | base | medida | 1035 por la regla general **[Supuesto, sin verificar]** |
| 21 | LDL | 1040 | base | **medida (LDL directa)** **[Lab]** | LDL (una sola determinación **[Lab]**) |
| 22 | HIERRO | 343 | base | medida | 343 por la regla general **[Supuesto, sin verificar]** |
| 23 | BD | 1102 | base | medida | ítem BD del hepatograma 481 **[Lab]** |
| 24 | BT | 1101 | base | medida | ítem BT del hepatograma 481 **[Lab]** |
| 25 | LAC | 592 | base | medida | 592 LACTATO **[Hecho]** (código igual al del protocolo 167662) |
| 26 | PU | 767 | base | medida | 767 por la regla general **[Supuesto, sin verificar]** |
| 27 | BT W | 1106 | Wiener | medida | ítem BT del hepatograma 481 |
| 28 | BD W | 1105 | Wiener | medida | ítem BD del hepatograma 481 |
| 29 | FAL W | 3571 | Wiener | medida | ítem FAL del hepatograma 481 |
| 30 | PCR GT LAB | 7611 | **GT Lab** [Supuesto: marca de reactivo, por el nombre] | medida | la misma que PCR (761) [Supuesto] |
| 31 | UREA WIENER | 9021 | Wiener | medida | 902 UREA **[Lab]** (ejemplo dado por el laboratorio) |
| 32 | GLU WIENER | 4121 | Wiener | medida | 412 GLUCOSA |
| 33 | TG WIENER | 8761 | Wiener | medida | 876 TRIGLICERIDOS |
| 34 | LDL WIENER | 10401 | Wiener | medida | LDL |
| 35 | CREA WIENER | 1922 | Wiener | medida | 192 CREATININA |
| 36 | Diuresis | 1931 | — | **dato tipeado en el equipo** **[Lab]** | 1931 por la regla general **[Supuesto, sin verificar]** |
| 37 | Crea Suero | 1921 | — | dato tipeado en el equipo [Supuesto: es la "creatinina en sangre cargada por el usuario" para el clearance] | 1921 por la regla general **[Supuesto, sin verificar]** |
| 38 | Clearence | 193 | — | **calculada por el equipo** **[Lab]** | 193 por la regla general **[Supuesto, sin verificar]** |
| 39 | Prot 24 hs | 7671 | — | medida o calculada: no se sabe | 7671 por la regla general **[Supuesto, sin verificar]** |
| 40 | Creat 24 hs | 1923 | — | medida (creatinina en orina de 24 h **[Lab]**) | 1923 por la regla general **[Supuesto, sin verificar]** |
| 41 | LDLc | 10402 | — | **calculada** **[Lab]** | LDL |
| 42 | BI | 1103 | base | **calculada** **[Lab]** | ítem BI del hepatograma 481 **[Lab]** |
| 43 | Ca IONICO | 134 | — | **calculada** **[Lab]** | 134 por la regla general **[Supuesto, sin verificar]**. Operandos: CA y proteínas totales **[Lab]** (03/12); las proteínas totales no tienen código en el equipo |
| 44 | Ca corregido | 1331 | — | **calculada** **[Lab]** | 1331 por la regla general **[Supuesto, sin verificar]** |
| 45 | BI W | 1104 | Wiener | calculada | ítem BI del hepatograma 481 |
| 46 | Col-No-HDL | 3910 | — | **calculada** **[Lab]** | 3910 por la regla general **[Supuesto, sin verificar]** |

"Variante base" significa sin sufijo. El laboratorio dijo que por defecto los reactivos son de Biotécnica **[Lab]**, pero la pantalla no lo dice prueba por prueba.

"Sin verificar" significa que ningún protocolo de ejemplo trae esa práctica. Se carga con la regla general y se verifica con el primer protocolo real que la pida (el catálogo guarda un estado verificado / sin verificar por fila).

## 2. Lo que confirma o corrige este documento

| Tema | Antes | Ahora |
|---|---|---|
| ¿El código del equipo es el código de práctica del LIS? | Visto solo con 412 | Sí en las 7 pruebas que aparecen en los protocolos de ejemplo: 412, 902, 192, 420, 174, 876, 592 **[Hecho]**. Las variantes de reactivo y los ítems de paneles tienen códigos propios. |
| Lactato | Se suponía que lo hacía el equipo de gases | **Lo hace el BS-200E** (LAC 592) **[Hecho]**. Se corrige [05](05-entrada-de-protocolos-pdf.md) §2.4. |
| Cloro (168) y ácido base (05) | Supuesto en gases o iono | No están en la lista, que está completa **[Lab]**: **no los hace el BS-200E** **[Hecho]**. |
| Hepatograma 481 | Composición confirmada por el laboratorio | Todos sus ítems tienen código en el equipo: GOT 873, GPT 874, FAL 357, BT 1101, BD 1102, BI 1103, más variantes Wiener **[Hecho]**. |
| Variante Wiener = código base + un dígito | Costumbre informada por el laboratorio | **No siempre:** FAL 357 → 3571, UREA 902 → 9021 y GLU 412 → 4121 sí siguen la costumbre, pero **CREA 192 → 1922** (1921 es "Crea Suero"), **BT 1101 → 1106**, **BD 1102 → 1105** y **BI 1103 → 1104** no **[Hecho]**. Confirma que la variante **nunca** se deduce del código: cada código se carga explícito. |
| Marcas de reactivo | Biotécnica y Wiener | Aparece una tercera: **PCR GT LAB** (7611). La variante se modela como marca libre, no como sí/no Wiener. |
| LDL | Una determinación, con calculada y directa | Hay **tres** códigos: LDL 1040, LDL WIENER 10401 y LDLc 10402. Todos van a la misma determinación LDL. LDL 1040 es la directa y LDLc 10402 la calculada **[Lab]**. |
| Clearance (Q19) | No se sabía si el equipo transmite los datos tipeados | Diuresis (1931) y Crea Suero (1921) **tienen código LIS**, así que el equipo debería transmitirlos como resultados aparte [Supuesto hasta probarlo]. Si llegan, el middleware puede mostrar al lado del clearance la diuresis y la creatinina tipeadas, y comparar esta con la CREA 192 medida del mismo protocolo ([06](06-cruce-y-asignacion.md) §6bis). |
| Pruebas sin código de la base (BT W, UREA W) | Sin código al 28/11 | Ahora tienen código: BT W 1106, UREA WIENER 9021 **[Hecho]**. Cierra D16. |

## 3. Inconsistencias y dudas

### 3.1 Albúmina: 015 en la pantalla, 86 en el control de calidad

La base registra **ALB = 86**, tomado de `OBR-2` del mensaje de control de calidad del 5/11 **[Hecho]**. La pantalla muestra **ALB = 015** **[Hecho]**. El laboratorio aclara que el 86 vino de un **control** y que puede ser por eso **[Lab]**: es compatible con que, en los mensajes de control, `OBR-2` lleve otro número (el manual lo llama "código de la prueba", no "Cód en LIS"). **[Pendiente]** de revisar con un control nuevo de albúmina.

No afecta a pacientes: los controles van por un circuito separado y **nunca se asignan a un protocolo** (R14, R15; [03](03-modelo-de-datos.md) `control_recibido`). Para identificar la prueba de un control no se usa el mapeo de pacientes, hasta saber qué número trae `OBR-2`.

### 3.2 Ceros a la izquierda

ALB **015** y AMI **022** tienen cero a la izquierda en la pantalla. No se sabe si el equipo transmite `015` o `15` en `OBX-3` **[Pendiente]** (Q25). El protocolo del LIS también usa ceros (`05-`, `001-`) **[Hecho]**. Regla propuesta: comparar los códigos **como texto exacto**. Si llega un código sin mapeo que solo difiere en ceros a la izquierda de uno mapeado, no se asigna solo: va a "sin asignar" con la sugerencia.

### 3.3 Variantes activas y "Para muest existent"

La pantalla no muestra qué variante está habilitada; eso se configura en otro lado del equipo. El middleware tiene su propio interruptor por variante (D22). Las dos configuraciones pueden quedar desalineadas: por eso un resultado de una variante deshabilitada en el middleware va a "sin asignar", no se pierde.

### 3.4 Parámetros de comunicación visibles en la pantalla

Aparecen en las capturas **[Hecho]** y sirven para pendientes de la base:

| Parámetro | Valor | Relación |
|---|---|---|
| IP host LIS / Puerto | 172.16.0.187 / 5150 | Igual que la base. Cambiará cuando el middleware reemplace al receptor (P-D8). |
| Modo bidireccional | apagado | Igual que la base. |
| Enviar result tras cada muestra | marcado | Igual que la base. |
| Conectar a LIS al encender | **desmarcado** | Si el equipo se reinicia, puede no reconectarse solo. Hay que verificarlo; el estado de conexión (R4) lo haría visible. |
| Lím tiemp esp envío | 5 | Probablemente segundos [Supuesto]. |
| Lím tiem espe respu | 5 | Probablemente el tiempo que el equipo espera el ACK [Supuesto]. Sería la respuesta parcial a P8 de la base: confirma que el criterio de 5 s usado en las pruebas era razonable. Qué hace al vencer sigue **[Pendiente]**. |
| Para muest existent | Omitir | Parece del modo bidireccional (apagado). Sin efecto hoy [Supuesto]. |
| Habilitar LIS | desmarcado en la captura de las 10:21, marcado en las de las 12:18 y 12:19 | Si alguien lo desmarca, el equipo no transmite nada. El estado de conexión lo muestra. |

## 4. Cómo se carga en el sistema

Cada fila de §1 es una fila de `mapeo_prueba` ([03](03-modelo-de-datos.md)), con `codigo_equipo` como texto exacto, la variante como marca libre (`biotecnica`, `wiener`, `gt_lab`) y el tipo (medida, calculada por el equipo, dato tipeado). La columna "Determinación del LIS" va al catálogo de prácticas ([05](05-entrada-de-protocolos-pdf.md) §5). Las filas "sin verificar" se cargan con la regla general (D28). Si la práctica del protocolo no coincide, el resultado llega igual, queda en "sin asignar" y no se pierde.

Unidades y decimales: solo se conocen por mensajes reales para GLU (g/L), GOT y GPT (U/L) **[Hecho]**, y por los informes del LIS para algunas otras ([05](05-entrada-de-protocolos-pdf.md) §8). El resto se completa con la configuración de cada prueba en el equipo (pantalla *Parámetr*) **[Pendiente]**.

**Implementado en H6 (03/12).** Decisiones de MATI: la semilla va en JSON en git, la carga la migración `AddTestCatalog` una sola vez, todas las variantes quedan activas hasta que la web (H10) permita cambiarlas, y por ahora solo se cargan los datos de identificación (unidades, decimales y redondeo llegan en H10).

- **Semilla:** `src/LabMiddleware.Persistence/Seed/bs200e-catalog.json`. Tiene las 46 filas de §1 en su orden y 38 prácticas: las 30 de destino (29 simples y el hepatograma 481) y las 8 de los PDF de ejemplo que el BS-200E no hace (546 con Na y K, 168, 05, 475, 711, 1070, y 001 y 1001 como administrativas).
- **Variante:** `biotecnica` en las filas "base" (D22), `wiener`, `gt_lab` [Supuesto] y vacía en las filas "—".
- **Tipo:** `Measured`, `CalculatedByDevice`, `TypedInDevice` o `Unknown`. Prot 24 hs queda `Unknown`, como dice la tabla.
- **Verificado:** 21 de 46. Son las 7 prácticas de los ejemplos con sus variantes Wiener, y los ítems del hepatograma con las suyas. Las otras 25 se cargaron por la regla general.
- **LDL:** las tres filas (1040, 10401 y 10402) van a la práctica **1040** por la regla general, sin verificar, porque esta tabla no da el código de la determinación LDL.
- **Prueba:** `CatalogSeedTests` compara la semilla con esta tabla, fila por fila.
