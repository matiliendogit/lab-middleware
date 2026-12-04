# 01. Visión, alcance y registro de decisiones

## 1. Propósito

Automatizar y ordenar los resultados de los autoanalizadores por protocolo de paciente, para eliminar la transcripción manual, el copiado de datos y el pegado de tickets de los equipos. **[Decisión]**

El middleware **no es fuente de verdad**. Los bioquímicos pasan los resultados al LIS final, que es donde se validan. El middleware entrega una hoja por protocolo (impresa o en PDF) con los resultados ordenados. **[Decisión]**

Consecuencia de diseño: el sistema puede ser estricto con lo dudoso (mandarlo a revisión) sin bloquear el trabajo, porque el último control lo hace una persona en el LIS final. Esto no autoriza a ser descuidado: un valor mal asignado en la hoja puede pasarse al LIS sin que nadie lo note. Por eso la regla central del cruce es **nunca asignar solo cuando hay duda** ([06](06-cruce-y-asignacion.md)).

## 2. Alcance

### Dentro (versión 1)

| Función | Origen |
|---|---|
| Recibir resultados del BS-200E por TCP/HL7 y confirmarlos (ACK) | Base, R1 a R13 |
| Guardar los bytes recibidos sin modificarlos | R8, R37 |
| Leer los PDF de protocolo de una carpeta compartida y armar el protocolo virtual | **[Decisión]** |
| Cruzar resultados con protocolos, en cualquier orden de llegada | **[Decisión]**, R16, R17 |
| Cola de resultados sin asignar y asignación manual por el operador | **[Decisión]**, R19 a R21, D24 a D26, R34 |
| Editar valores, nombres y números de protocolo con marca, conservando el original | **[Decisión]**, R37 |
| Factor de dilución manual como campo dedicado | **[Decisión]** |
| Mapeo editable por prueba (código equipo, código y nombre LIS, unidad, decimales) | R27 |
| Hoja por protocolo, imprimible o PDF, también parcial | **[Decisión]** |
| Web interna en la LAN, hasta 4 puestos simultáneos | **[Decisión]** |
| Recibir y mostrar aparte los controles de calidad | R14, R15, R35 |
| Estado de la conexión con el equipo | R4, R36 |

### Fuera (por ahora)

- Hematología, gases, iono y hemocultivos (hemocultivos tendrá resultados cualitativos). La arquitectura les deja lugar con adaptadores por equipo. **[Decisión]**
- Modo bidireccional (enviar pedidos al equipo). Está apagado en el equipo **[Lab]**.
- Enviar resultados al LIS final. La arquitectura deja el puerto de salida previsto, sin implementarlo.
- **Seguimiento de controles internos de calidad** (gráficos, reglas, lotes). Es una fase futura pedida por el laboratorio **[Lab]**: en la versión 1 los controles se reciben, se guardan y se muestran aparte, y el modelo queda preparado ([03](03-modelo-de-datos.md) §3).
- Usuarios, claves e identificación del operador **[Decisión]**, ver D12.
- Guardar datos más allá de la ventana de retención (24 h iniciales) **[Decisión]**.
- Acceso desde internet o nube. **[Decisión]**

### Visión a largo plazo (no es alcance de la versión 1)

La meta final de MATI es un **LIS completo híbrido (local + web)** con interfaces a los equipos, más una **app de stock como PWA móvil**. Todo compartiría un mismo front React que consume APIs del backend .NET (D31). **[Decisión]** 01/12

Comentario crítico: esta visión justifica elegir tecnologías que no cierren puertas (API separada del front, D31), no construir hoy piezas de esa visión (K11). Un despliegue web o híbrido trae problemas que la versión 1 evita a propósito (usuarios y permisos, exposición a internet, sincronización entre local y nube, datos de pacientes fuera del laboratorio) y requerirá su propio diseño.

## 3. Registro de decisiones

Cada decisión indica quién la tomó. Las [Propuesta] están abiertas a revisión; las [Decisión] solo se reabren si el usuario lo pide.

| N.º | Decisión | Origen | Comentario crítico |
|---|---|---|---|
| D1 | Aplicación web interna en la LAN, servida desde una PC host siempre encendida. No aplicación de escritorio. | [Decisión] | Correcto para 4 puestos: una sola instalación y una sola base. El costo es que la PC host pasa a ser un punto único de falla (ver riesgo K3 en [08](08-pruebas-y-riesgos.md)). |
| D2 | Un solo proceso desplegable (monolito modular), sin microservicios. | [Decisión] | Adecuado al tamaño. El riesgo es que una falla de la web afecte la recepción; se mitiga con aislamiento interno y con la frontera del diario, que permite sacar el receptor a un servicio propio sin rehacer nada ([02](02-arquitectura-general.md) §6). |
| D3 | PostgreSQL local como servicio de Windows en la PC host, en lugar de SQLite. | [Decisión] | Justificado por la posible evolución a LIS completo y por la concurrencia de 4 puestos más el receptor. Agrega administración: servicio, actualizaciones y backups (pendiente P-D5). |
| D4 | Plataforma .NET, PdfPig para leer PDF, QuestPDF o equivalente para generar. | [Decisión] | .NET 8 terminó su soporte el 10/11/2026. Se propone **.NET 10 (LTS, soporte hasta noviembre de 2028)**, **condicionado a que la PC host tenga Windows 10 u 11 de 64 bits, actualizado**. Si la PC host tuviera Windows 7 (como la PC del BS-200E), no sirve: ni .NET 10 ni las versiones vigentes de PostgreSQL se instalan ahí, y habría que cambiar de PC o de sistema operativo (Q20). La versión mínima exacta de Windows 10 se verifica en la lista oficial de sistemas soportados antes de instalar. Revisar también la licencia de QuestPDF: la Community es gratuita solo bajo ciertos umbrales de facturación de la organización. |
| D5 | El receptor responde el ACK sin depender de la base ni de la interfaz: escribe los bytes en un diario en disco, confirma y recién después procesa. | [Propuesta] basada en R8, R11, R12 | Es la misma estrategia que ya funcionó en ReceptorLis 2.1 (escritura forzada a disco antes del ACK, 22 a 38 ms) **[Hecho]**. |
| D6 | Dos capas de datos: inmutable (bytes y mensaje tal como llegó) e interpretación editable (asignación, valor mostrado, nombres, números de protocolo). Cada cambio conserva el original. | [Decisión], R8, R37 | — |
| D7 | Ediciones con marca y motivo de una lista extensible: dilución manual, corrección, dudoso, repetición. | [Decisión] | — |
| D8 | La dilución manual se carga como **factor** en un campo dedicado; el sistema calcula el valor mostrado. No se edita el número a mano. | [Decisión] | Evita errores de cálculo. Riesgo: aplicar un factor manual sobre un valor que el equipo ya diluyó automáticamente (doble multiplicación). Ver [06](06-cruce-y-asignacion.md) §6.3. |
| D9 | La hoja impresa muestra **una sola marca** en lo editado. El original queda guardado y visible en pantalla. | [Decisión] | Con una sola marca, quien lee la hoja no sabe si fue dilución o corrección. Es aceptable porque el bioquímico puede consultarlo en la web; se propone una leyenda al pie con el significado de la marca. |
| D10 | Todos los operadores pueden editar. | [Decisión] | — |
| D11 | Los resultados que no coinciden con ningún protocolo se reciben igual y van a "sin asignar". El sistema sugiere candidatos pero **nunca asigna solo cuando hay duda**. | [Decisión], R19 a R22 | Ver Q9: qué cuenta exactamente como "sin duda". |
| D12 | No se identifica al operador en cada acción por ahora ("menos pasos es mejor"). | [Decisión] | **Riesgo objetivo:** el historial dirá qué cambió y cuándo, pero no quién. Esto **contradice parcialmente R37** de la base ("con quién y cuándo"). Se respeta la decisión y se deja el campo `operador` opcional en todas las tablas de auditoría, para agregarlo después sin migrar datos ni rehacer pantallas ([03](03-modelo-de-datos.md) §5). Alternativa de bajo costo, si en algún momento se quiere: elegir el nombre del operador una vez por puesto al abrir la web, sin clave. |
| D13 | Hoja por protocolo, no por paciente. Un paciente con varios protocolos tiene varias hojas. | [Decisión] | — |
| D14 | Se imprime parcial si faltan resultados. El operador decide siempre. | [Decisión] | La hoja parcial debe decirlo de forma visible para que no se tome por completa ([07](07-interfaz-y-salida.md)). |
| D15 | Las determinaciones pedidas que el BS-200E no hace, o que todavía no llegaron, aparecen en la hoja con una marca mínima de pendiente. | [Decisión] | — |
| D16 | ~~Las pruebas sin código LIS (BT W, UREA W) se van a codificar en el equipo.~~ **Cerrada (30/11):** ya tienen código (BT W 1106, UREA WIENER 9021) y la lista del equipo no tiene pruebas sin código ([09](09-mapeo-codigos-bs200e.md)). | [Decisión] | El estado "sin código" queda en el modelo para pruebas futuras. |
| D17 | El PDF del protocolo se lee por coordenadas sobre el texto nativo, con validación estricta y cola de rechazo. La carpeta se sondea periódicamente (no `FileSystemWatcher`), se usa hash para idempotencia y se espera a que el archivo termine de escribirse. | [Decisión] | **Actualizado el 30/11 con los ejemplos:** el texto nativo está confirmado **[Hecho]**, pero la columna derecha del encabezado se corre entre archivos, así que la lectura se hace por **rótulos de anclaje** y renglones, no por rectángulos fijos ([05](05-entrada-de-protocolos-pdf.md) §4). Los PDF salen de "Microsoft Print To PDF" (Q11). |
| D18 | El protocolo se tipea a mano en "Pacient" (`PID-5`), a veces con texto extra. | [Lab], [Decisión] | Principal fuente de error de cruce: tipeo. De ahí la cola sin asignar. |
| D19 | Red: subred propia para los equipos, IP fijas, PC host con dos placas de red. | [Propuesta] | Ver [02](02-arquitectura-general.md) §5. Hoy el BS-200E ya está en la LAN 172.16.0.x **[Hecho]**: la subred propia es recomendable pero no imprescindible para el BS-200E. |
| D20 | Retención por **jornada de 7:00 a 7:00** (hora local de la PC host). Los datos se conservan al menos 24 h después de cerrada su jornada. | [Decisión] 30/11 | Un borrado duro justo a las 7:00 haría perder un protocolo que llegó a las 6:50. Regla concreta en [03](03-modelo-de-datos.md) §6: a las 7:00 del día D se purga la jornada D-2 y anteriores. Cada dato se conserva entre 24 y 48 h. |
| D21 | **Separador decimal: coma**, uniforme en toda la hoja y en la web, siempre igual. | [Decisión] 30/11 | Correcto: el informe del LIS mezcla punto y coma, y una hoja uniforme evita errores al tipear. Solo afecta la presentación: internamente el valor es decimal exacto y el HL7 se sigue leyendo con punto (R24). Ojo con el separador de miles: no usarlo, para que `1.015` no se confunda con un decimal. |
| D22 | Las pruebas con sufijo **W** usan reactivos **Wiener**; las demás, por defecto, **Biotécnica**. Según el stock se usa una u otra, y cada variante **se habilita o deshabilita**. **Cada variante tiene su propio código en el equipo** (el equipo no admite códigos repetidos): por costumbre, la Wiener lleva el código base con un dígito más al final, p. ej. urea 902 y urea Wiener 9021. | [Decisión] [Lab] 30/11; ver [09](09-mapeo-codigos-bs200e.md) | En el mapeo, los dos códigos del equipo apuntan a la misma determinación del LIS (902). **No** se deduce la variante quitando el último dígito: es una costumbre, no una regla, y un código como 9021 también podría ser otra práctica. Cada código se carga explícito en el mapeo. Consecuencia: el código del equipo **no siempre** es el código del LIS (sí en Biotécnica, como GLU 412). **Confirmado con la lista del equipo:** la costumbre no siempre se cumple (BT 1101 → BT W 1106; CREA 192 → CREA WIENER 1922) y aparece una tercera marca (PCR GT LAB 7611). La variante es una marca libre. |
| D23 | Las determinaciones calculadas (bilirrubina indirecta, colesterol no HDL, LDL calculada, clearance de creatinina, calcio corregido, calcio iónico) **las calcula y transmite el BS-200E**. El middleware **no calcula nada** en la versión 1. Los datos que entran a mano (diuresis, creatinina en sangre para el clearance) se cargan **en el equipo**, no en el middleware. | [Lab] 30/11 | Corrige la versión anterior de esta decisión, que suponía cargar la diuresis en el middleware. Riesgos que quedan: un valor calculado por el equipo no se entera de las ediciones que se hagan después en el middleware (dilución o corrección de un operando), y el clearance depende de lo que el operador tipee en el equipo. Ver [06](06-cruce-y-asignacion.md) §6bis. |
| D24 | **Que un mismo protocolo aparezca en varias muestras del equipo es normal y nunca bloquea nada.** Pasa por muestras largadas en dos posiciones, varios tubos, repeticiones, diluciones u orina. Se recibe todo y después se asigna. | [Decisión] 30/11 | **Reemplaza R22 de la base** ("mandar las dos a revisión"). Se pierde una alarma contra el error de tipeo (dos pacientes con el mismo número). Para no perderla del todo, se compara el texto extra de `PID-5` con el apellido del PDF y, si contradice, se avisa ([06](06-cruce-y-asignacion.md) §2). |
| D25 | **Muestra diluida a mano:** se carga como muestra nueva y en "Pacient" se agrega un sufijo, p. ej. `167541 DIL 1/5`. | [Lab] 30/11 | El middleware lee el factor del sufijo y lo **propone**; el operador lo confirma. Nunca se aplica solo ([06](06-cruce-y-asignacion.md) §6.2). Cierra Q1. |
| D26 | **Paciente con varios protocolos:** hoy se tipea `167604/5` (protocolos 167604 y 167605) porque suele haber un solo tubo. MATI propone pedir que se alicuote un tubo por protocolo. | [Lab] [Decisión] 30/11 | Alicuotar es lo más limpio, pero no va a cumplirse siempre. El middleware **soporta igual** el formato `167604/5`: reconoce los dos protocolos, propone a cuál va cada resultado según qué pidió cada uno y el operador confirma ([06](06-cruce-y-asignacion.md) §3). Cierra Q3. |
| D27 | Los números de protocolo son **únicos y no se reinician**. | [Lab] 30/11 | El número solo alcanza como clave del cruce, sin fecha. Cierra Q2. |
| D28 | En el equipo se carga el **mismo código que la práctica tiene en el LIS**, salvo que choque con otra determinación. | [Lab] 30/11 | Permite precargar el catálogo, pero cada código se marca "sin verificar" hasta que aparezca en un protocolo real. Las excepciones existen (ácido úrico: 904 en el equipo y 905 en el LIS, sin verificar). |
| D29 | El middleware corre por ahora en **LABO-05**, pero la PC puede cambiar. Todo lo que depende de la PC (IP y puerto de escucha, IP autorizadas del equipo, ruta de la carpeta de PDF, carpeta del diario, conexión a PostgreSQL, hora de inicio de jornada) va en **configuración**, nunca fijo en el código. | [Lab] 30/11 | Mudar de PC es reinstalar, copiar la configuración y cambiar la IP en el equipo. |
| D30 | **Asignación automática solo con coincidencia exacta y única**; el resto lo confirma el operador. | [Lab] 30/11 | Cierra Q9. Ya era el diseño de [06](06-cruce-y-asignacion.md) §3. |
| D31 | Interfaz web como **front React separado** (Vite + TypeScript) que consume una **API REST** del backend .NET. El front vive en una carpeta propia del mismo repositorio y la API sirve el front ya compilado desde el mismo proceso. Tiempo real con SignalR solo si hace falta. | [Decisión] 01/12, reemplaza la elección del 30/11 (Blazor Server) | Motivo del cambio: la visión a largo plazo (LIS híbrido y app de stock PWA, §2) comparte un front React, y MATI tiene más experiencia en React. Blazor Server necesita una conexión permanente con el servidor y no sirve sin conexión ni como PWA. **Costo:** dos lenguajes (C# y TypeScript), un contrato de API que mantener, y Node.js en la PC de desarrollo (no en producción). **Riesgo nuevo:** JavaScript no tiene decimal exacto; los valores viajan como texto y el front no calcula (K28). Librería de UI: MUI (D32) ([02](02-arquitectura-general.md) §6). |
| D32 | Componentes del front con **Material UI (MUI)**, por ahora la única librería de UI. Paleta **apta para salud: blanco, gris y azul**, con colores de estado de contraste WCAG AA. Tema concreto en [07](07-interfaz-y-salida.md) §1.1. | [Decisión] 01/12 | Correcto para un junior: tablas, diálogos y formularios listos y accesibles. Costo: MUI pesa y su estética es reconocible; no importa en una LAN de 4 puestos. El color nunca es la única señal (daltonismo): todo estado lleva texto o ícono. "Por ahora" significa que cambiar de librería más adelante obliga a rehacer pantallas, no solo el tema. |
| D33 | **Dilución automática del equipo: nunca definitiva sin confirmar.** Los bioquímicos prefieren diluir a mano (`DIL 1/N`, D25) porque no confían en la dilución automática, pero no siempre saben de antemano qué muestra la necesita. Todo resultado con indicio de dilución automática o repetición del equipo va a **revisión** con la marca "dilución automática", y la hoja lo muestra como pendiente hasta que el operador lo acepte o lo reemplace por una dilución manual. El receptor no supone un solo resultado por prueba: guarda todo lo que llegue. | [Lab] [Decisión] 01/12 | Mientras P-D2 siga pendiente, el indicio más seguro es que llegue **más de un resultado de la misma prueba para la misma muestra**, que ya es un duplicado (R18) y va a revisión. El caso que no se puede detectar hoy es el del equipo que manda un solo valor ya diluido y sin marca: ese pasaría como normal (K30). Por eso es prioritario forzar una dilución en H14. |

## 4. Pendientes técnicos (no suponer)

Los de la base (P1 a P11) siguen vigentes. Se agregan los del diseño:

| N.º | Pendiente | Impacto si no se resuelve |
|---|---|---|
| P-D1 | Formato real del PDF de protocolo. **En parte resuelto el 30/11** con dos ejemplos ficticios ([05](05-entrada-de-protocolos-pdf.md) §2). Falta: un protocolo de varias páginas, variantes del renglón libre, y cómo se generan los PDF en la rutina (Q11). | Con dos ejemplos se puede construir el lector, pero no darlo por probado. |
| P-D2 | **Qué transmite el equipo cuando diluye solo.** **[Lab] 01/12:** si una muestra supera el rango de cuantificación del reactivo, el BS-200E la diluye automáticamente y repite; mientras tanto el test sigue en curso y no muestra el valor final hasta terminar. **[Pendiente]** qué sale por la red: ¿un resultado parcial y después el final, un solo resultado con una marca (`OBX-8`, `OBX-11` u otro campo), o nada hasta el final? Se verifica forzando una en H14. | Sin saberlo, un valor de dilución automática podría tomarse como definitivo, o un valor parcial como final. El diseño tolera cualquiera de los casos (D33). |
| P-D9 | **Rangos de referencia.** **[Lab] 01/12:** no están definidos y el equipo tampoco los tiene configurados, así que `OBX-7` y `OBX-8` llegarán vacíos. | Por ahora no se marca "fuera de rango". El diseño deja lugar para rangos configurables en el middleware más adelante ([03](03-modelo-de-datos.md) §2). |
| P-D3 | Qué llega en una repetición (es P5 de la base). | El tratamiento de R18 se diseña genérico hasta verlo. |
| P-D4 | Unidades y decimales en el LIS, y método de redondeo (P10 de la base). | La hoja puede mostrar un valor distinto del que el bioquímico espera pasar. |
| P-D5 | Despliegue, actualización y backups de PostgreSQL en la PC host. | Sin backup, una falla de disco pierde el día de trabajo (aunque el LIS no se afecte). |
| P-D6 | Usuarios y claves a futuro. | Ver D12. |
| P-D7 | ~~Retención exacta y cómo se cuenta.~~ Resuelto (D20). | — |
| P-D8 | Reemplazo de ReceptorLis 2.1: el equipo manda a una sola IP y puerto **[Lab]**. Por ahora el middleware corre en **LABO-05** (172.16.0.187), donde está hoy el receptor, así que no hace falta cambiar la IP en el equipo; hay que apagar ReceptorLis 2.1 antes de iniciar el middleware, porque los dos no pueden escuchar el mismo puerto. | Si después se cambia de PC, se cambia la IP en la pestaña LIS del equipo y la configuración del middleware (D29). |

## 5. Preguntas abiertas para el laboratorio

Se pidió preguntar antes de asumir. Estas preguntas cambian el diseño; las tres primeras son las más importantes.

| N.º | Pregunta | Por qué importa |
|---|---|---|
| Q1 | ~~¿Cómo se carga en el equipo una muestra diluida a mano?~~ **Respondida (30/11):** como muestra nueva, con `DIL 1/5` (por ejemplo) en "Pacient" (D25). | — |
| Q2 | ~~¿El número de protocolo es único?~~ **Respondida (30/11):** único y no se reinicia (D27). La fecha del protocolo puede ser anterior al proceso **[Hecho]**, y el cruce no la usa. | — |
| Q3 | ~~¿Un mismo tubo puede corresponder a varios protocolos?~~ **Respondida (30/11):** sí, se tipea `167604/5` (D26). | — |
| Q4 | ~~Pruebas sin código: ¿se cargan a mano en el sistema o en papel?~~ **Respondida (30/11):** las variantes W tendrán código propio (D22) y la diuresis se carga en el equipo (D23). La carga manual en el middleware queda solo como recurso excepcional, con motivo `carga_manual`. | — |
| Q5 | ~~Controles de calidad: ¿verlos o solo guardarlos?~~ **Respondida (30/11):** en la versión 1 se reciben, se guardan y se muestran aparte, sin asignarlos nunca a un protocolo. El seguimiento de controles internos es una fase futura **[Lab]**. | — |
| Q6 | ~~¿Dónde corre el middleware?~~ **Respondida (30/11):** en LABO-05 por ahora; puede cambiar (D29). | — |
| Q7 | ¿Qué datos del paciente debe mostrar la hoja? El PDF trae: número, edad, hora, paciente, médico, obra social (truncada), fecha, DNI, saldo y un renglón libre ("UTI C5"). | Propuesta: número, paciente, edad, fecha y renglón libre. DNI y saldo no se guardan salvo pedido expreso. **Decisión de MATI (03/12, H7):** se guardan nombre, edad, médico y obra social, además del número, la fecha, la hora y el renglón libre; el DNI y el saldo no se guardan nunca. **Decisión de MATI (03/12, H11):** la hoja muestra número, fecha, paciente, edad, médico, obra social y renglón libre. |
| Q8 | ~~¿Desde cuándo se cuentan las 24 h?~~ **Respondida (30/11):** desde las 7:00 (D20). | — |
| Q9 | ~~¿Se asigna solo cuando la coincidencia es exacta y única?~~ **Confirmado (30/11):** sí, solo en ese caso. Todo lo demás lo confirma el operador. | — |
| Q10 | ¿Dónde se imprime? **Se define más adelante** [Lab]. La hoja se genera como PDF e imprime desde el navegador del puesto, así que no depende de esta respuesta para construirse. | — |
| Q11 | ~~¿Quién genera los PDF y cómo?~~ **Respondida (30/11):** administrativos, técnicos y bioquímicos, **cada uno a mano**. El nombre del archivo es libre, aunque suele seguir el patrón de los ejemplos (`P número APELLIDO`). | La identificación sale **solo del contenido** del PDF, nunca del nombre. Riesgo K17: un protocolo que nadie imprime deja sus resultados en "esperando protocolo". |
| Q12 | ¿Cuáles prácticas hace el BS-200E? **En curso (30/11):** el laboratorio envía un PDF con las prácticas y códigos del BS-200E; todavía no llegó. | Define qué aparece como "no la hace este equipo". No se cargan códigos hasta tenerlo. |
| Q13 | Composición de los paneles. **Respondida para el hepatograma (30/11):** GOT, GPT, FAL, BT, BD y BI; la BI es calculada. Falta saber el código del equipo de cada ítem (llega con el PDF de Q12) y la composición de otros paneles. | — |
| Q14 | ~~¿Qué separador decimal usa la hoja?~~ **Respondida (30/11): coma, uniforme** (D21). | — |
| Q15 | ¿Se carga 902 como código de UREA W, y cuál para BT W? **Respondida en parte (30/11):** W significa reactivo Wiener, una variante que reemplaza a la de Biotécnica según el stock (D22). Los códigos llegan con el PDF de Q12. | — |
| Q16 | ~~¿Qué código transmite cada variante?~~ **Respondida (30/11):** códigos distintos (902 y 9021), ver D22. Si las dos variantes están activas y se corren sobre la misma muestra, llegan dos resultados de la misma determinación: R18. | — |
| Q17 | ~~¿Quién calcula las determinaciones calculadas?~~ **Respondida (30/11):** el BS-200E (D23). | — |
| Q18 | ~~LDL calculada y medida~~ **Respondida (30/11):** el equipo **siempre** manda la calculada (igual que BI y demás calculadas). En el LIS y en el informe es **una sola determinación: LDL**. Los límites del criterio son **excluyentes**: la calculada vale si TG < 150 y 70 < LDL < 120 (interpretación de "los límites están excluidos del rango"; confirmar que TG = 150 también la invalida). | — |
| **Q19** | Clearance y calcio corregido. La orina de 24 h va como otra muestra con el mismo protocolo **[Lab]**. En la lista del equipo, Diuresis (1931) y Crea Suero (1921) **tienen código**, así que probablemente se transmiten **[Supuesto]** ([09](09-mapeo-codigos-bs200e.md) §2). **Pendiente de una prueba en el equipo:** qué llega realmente para la orina, el clearance y el calcio corregido. | Si Diuresis y Crea Suero llegan, se muestran junto al clearance. |
| Q20 | ~~¿Qué Windows tiene la PC host?~~ **Respondida (30/11): Windows 10 de 64 bits.** .NET 10 LTS confirmado (D4). | — |
| Q21 | ~~Formato de la dilución~~ **Respondida (30/11): siempre `DIL 1/N`.** Cualquier otra forma va a revisión sin factor. | — |
| Q22 | ~~Formato de varios protocolos~~ **Respondida (30/11):** el sufijo reemplaza los **últimos dígitos** del número base, tantos como tenga el sufijo (`167599/600` → 167599 y 167600). Hasta 3 protocolos es lo habitual; 4 nunca pasó. | Ver [04](04-adaptador-bs200e.md) §4.1. |
| Q23 | ~~¿La lista del equipo está completa?~~ **Respondida (30/11):** sí, las 3 capturas tienen todas las determinaciones y cálculos. | — |
| Q24 | Albúmina 015 en pantalla y 86 en el control del 5/11. **En parte respondida (30/11):** el 86 vino de un control; puede ser que los controles traigan otro número. Queda **[Pendiente]** de revisar con un control nuevo. No afecta a pacientes. | — |
| Q25 | ¿El equipo transmite `015` y `022` con el cero adelante? | Se resuelve con el primer resultado de ALB o AMI. Mientras tanto se compara como texto exacto. |
| Q26 | ~~LDL y códigos sin verificar~~ **Respondida (30/11):** LDL 1040 es la directa y LDLc 10402 la calculada. Regla: el código del equipo es el del LIS salvo que choque con otro. Las 18 sin protocolo de ejemplo quedan como "igual al equipo, sin verificar"; ácido úrico 905 y CPK 190 son estimaciones de MATI, también sin verificar ([09](09-mapeo-codigos-bs200e.md)). | — |
