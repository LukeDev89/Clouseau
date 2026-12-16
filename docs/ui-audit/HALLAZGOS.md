# Auditoría visual de Quorum (antes de la base de layout)

Capturas en `docs/ui-audit/antes/<ancho>/<rol>-<ruta>.jpg` (1920x1080, 1366x768 y 390x844; `admin` = Laura Gómez, Administrador;
`colab` = Martín Pérez, Colaborador; `anon` = sin sesión), sacadas con `tests/Quorum.UiE2E/UiAudit/ScreenCaptureTests.cs` sobre la
empresa de ejemplo `DemoData` (13 personas, 2 equipos, 3 clientes con contratos, 7 proyectos, 5 semanas de horas, ausencias, muro con
comentarios, RAG semanal, feedback, incidencias, inventario y avisos). Las capturas son de página completa: el menú lateral fijo aparece
"cortado" o "suelto" en algunas por cómo Playwright arma la imagen, no por la pantalla real.

Las capturas de las pantallas ya migradas a la base están en `docs/ui-audit/despues/`.

## Problemas globales (causa común, resueltos en la base)

| Problema | Causa | Arreglo en la base |
| --- | --- | --- |
| Contenido "compactado en el centro": a 1920 quedan ~270px vacíos a cada lado. | `.q-content` con `max-width: 1200px; margin: 0 auto`. | `QPageShell` usa todo el ancho (Narrow/Medium solo cuando se justifica). |
| Páginas de 2670px a 1920 (2116 a 1366, 1140 a 390) con un panel en blanco a la derecha: "rompen márgenes". | Los `QDrawer` cerrados quedan fuera de la pantalla con posición absoluta y ensanchan el documento (barra horizontal). | `.q-drawer` fijo al viewport. |
| Dos tipografías: títulos de la barra superior, del login, de publicaciones, de fichas en "Space Grotesk". | `bassline-auth.css` del SDK pinta `h1, h2, h3` con su fuente de marca en toda la página. Además MudBlazor usa Roboto en las variantes que el tema no fija (subtitle, overline, h1 a h3). | Títulos de la app en Inter (`quorum.css`) y todas las variantes de `QuorumTheme` con la misma familia y escala. |
| Pestañas en mayúsculas, botones no. | Estilo por defecto de `MudTab`. | Pestañas sin mayúsculas, peso 500. |
| Tablas con tres estilos de cabecera (QTable, MudTable sueltas, MudSimpleTable). | Solo `QTable` tenía el estilo. | Cabecera estándar para toda tabla del área de contenido; `QDataTable` para datos en memoria. |
| Títulos de bloque sueltos fuera de tarjetas ("Mis pendientes", "Resumen de...", "Conexiones", "Equipos"), filtros a veces dentro y a veces fuera de la tarjeta de la tabla, botón "Nuevo" en cuatro lugares distintos. | Cada pantalla arma su encabezado y su barra a mano. | `QPageHeader Actions` (acciones de la página en la barra superior), `QToolbar` (filtros), `QSection` (bloques con título). |
| Estados vacíos y "sin permiso" pegados arriba, sin centrado vertical; la barra dice "Quorum" en "sin permiso". | `QEmptyState` sin alto; la vista sin permiso no fija título. | `QEmptyState Fill` y `QLoading Fill` centran en el alto visible; "sin permiso" con título. |
| En el celular el título de la barra se corta arriba y el subtítulo ocupa de 3 a 6 renglones y se monta sobre el contenido. | Barra de 85px fija sin regla móvil. | Barra de alto mínimo, título 20px, subtítulo oculto en 390 y acciones en una segunda fila. |
| Franja gris en el borde izquierdo en todas las pantallas de 390. | Sombra del menú lateral cerrado. | Sombra solo con el menú abierto. |
| Dos ítems activos a la vez en el menú (Mis horas + Cierre de horas, Inventario + Mis equipos). | `NavLink` con coincidencia por prefijo. | Un solo ítem activo: la ruta más larga que coincide (`Menu.ActiveRoute`). |
| Banner de error de Blazor ilegible (texto blanco sobre durazno). | Sin color de texto. | Texto oscuro. |
| Tablas en 390 sin etiquetas: cada celda es una fila suelta alineada a la derecha. | Faltan `DataLabel` en los `MudTd`. | No se arregla en la base: es parte de la migración de cada pantalla (receta). |
| Números con punto decimal ("8.00", "24.00") en campos numéricos; "1599 h" sin separador de miles; plurales "1 comentarios", "1 asignados", "Hasta 1 seguidos"; claves sin traducir ("Active", "New", "auth.login", "Absences.Requested", "UserSession"). | Formato y textos por pantalla. | Pendiente en cada lote (se listan abajo). |

## Por pantalla

### Acceso: /login, /forgot-password, /reset-password (migradas)
- Título en Space Grotesk y de tamaños distintos entre las tres pantallas (56px en login, 40px en las otras, con `style` inline).
- Botón "Ingresar" de 56px con texto de 14px; "Recordarme" (16px) y "¿Olvidaste tu contraseña?" (13px) en tamaños distintos en la misma línea.
- "Volver a ingresar" suelto debajo del botón con otro espaciado; subtítulo con palabra huérfana ("nueva.").
- Restablecer: ayuda de 11 a 12px gris casi ilegible; sin ícono de ojo como en el login; sin token no hay aviso de enlace inválido visible.
- 390: desaparecen el logo y la marca; en recuperar y restablecer el título se parte en dos renglones gigantes.

### / (Inicio)
- Saludo de la barra en Space Grotesk; títulos de publicaciones en dos fuentes distintas.
- La tarjeta "Muro" contiene otras tarjetas (compositor y publicaciones): bordes dobles y relleno acumulado.
- "Mis pendientes" flota fuera de las tarjetas, entre "Mi semana" y "Semanas para aprobar".
- Columna derecha con dos estilos de lista (13px en semanas, enlaces azules de 16px en Ausencias); la alerta de semana no enviada con texto más grande.
- Banner del anuncio cortado ("#Gener...") aunque hay lugar; compositor con "Adjuntar" de 13px y "Anuncio"/"General" de 16px; "Publicar" deshabilitado con otra altura que el select.
- "1 comentarios".
- 390: la cabecera de la publicación se rompe en 5 renglones (nombre partido, chevron solo, canal, "hace 8 / min"); íconos del compositor sueltos; select y "Publicar" con anchos distintos.

### /hours (Mis horas)
- 1920 y 1366: la fila de cabecera de la grilla (LUN a DOM, TOTAL) se sale ~60px de su tarjeta y tapa "Mis tareas" ("DAS Y RECIENTES").
- La columna TOTAL queda cortada: no se ven los totales por fila y el del día se ve a medias.
- Aparece el banner "Se produjo un error inesperado" (excepción no controlada en la pantalla, a investigar en el lote); a 390 tapa la grilla.
- Estados de las tareas sin traducir ("Active", "New").
- Barra con alturas y estilos mezclados: Semana/Mes más bajo que "Copiar semana anterior", "Hoy" parece deshabilitado, chip "Borrador" suelto.
- La franja de fin de semana no coincide con SÁB y DOM (arranca en VIE) y no cubre cabecera ni totales.
- Barra de progreso "25 de 40 h" suelta fuera de toda tarjeta; "Mis tareas" empieza a otra altura que el temporizador.
- 390: la grilla pierde todas las columnas de días (no se pueden cargar horas); "Completar día" y "Iniciar temporizador" cortados en dos renglones.

### /hours/closing (Cierre de horas)
- El título "Cierre de período" no coincide con el menú ("Cierre de horas").
- Tarjetas de mes de alturas distintas según si el nombre entra en un renglón: los botones "Cerrar" quedan a distintas alturas.
- "Ver pendientes" se parte en dos renglones al lado de "Cerrar", sin aspecto de botón.
- Chips de estado apilados en vertical (en 390 van en fila).
- "1599 h" sin separador de miles.
- Navegador de año (‹ 2026 ›) suelto arriba sin tarjeta; última fila con 2 tarjetas y hueco; a 1920 la grilla no llena el ancho.

### /hours/import (Importar horas)
- Ejemplo de cabecera CSV en inglés y monoespaciado; a 390 se corta sin scroll.
- Acciones repartidas: "Elegir archivo CSV" (relleno), "Descargar plantilla" (texto negro) arriba y "Vista previa" (contorno, deshabilitado) suelto abajo a la derecha.
- "Archivo" es una etiqueta de 16px, no un título de sección; ayuda en una sola línea muy larga a 1920.

### /absences (Ausencias)
- Pestañas en una franja blanca separada de todo; KPI de ~275px que no llenan la fila (hueco de ~290px) y con alturas distintas según cómo parte el texto.
- "1 asignados", "1 tomados".
- Chips de filtro fuera de la tarjeta de la tabla y "Nueva solicitud" dentro, en una fila propia vacía.
- La columna DECISIÓN muestra el nombre de quien decidió; la acción de cancelar no tiene cabecera ni etiqueta; DÍAS pegado a ESTADO.
- 390: tabla apilada sin etiquetas; pestañas cortadas ("C.") con flechas.

### /team (Equipo)
- Pestañas con espaciado irregular y sin íconos (en Ausencias tienen).
- Filtros fuera de la tarjeta y buscador gris de 700px dentro, sin alinear.
- Sin "seleccionar todo" en la cabecera; aprobar y rechazar como pulgares chicos sin texto ni tooltip y sin cabecera de columna.
- Chip "Enviada" de 11px, más chico que el resto; HORAS como "41" sin unidad (en Inicio dice "41 h").
- Colaborador: "No tenés permiso" con "Quorum" como título y el bloque pegado arriba.
- 390: tabla apilada sin etiquetas (8 renglones por persona), select de orden vacío, paginado partido en dos renglones.

### /settings/absence-types (Tipos de ausencia)
- "Nuevo tipo" suelto entre las pestañas y la tabla, fuera de toda tarjeta.
- Sin columna de acciones ni indicio de que la fila se edita; "DÍAS POR AÑO" con "-" en 6 de 7 filas (falta "Sin tope").
- "Hasta 1 seguidos"; hueco de ~400px entre REGLAS y DÍAS POR AÑO; ícono de la pestaña sin relación con ausencias.
- 390: tabla apilada sin etiquetas; punto de color separado del nombre; chips con alineación alternada.

### /settings/holidays (Feriados)
- Solo se puede borrar (no editar); NOMBRE se estira ~600px y el tacho queda aislado; ALCANCE siempre "Nacional".
- Una sola fila con navegador de año, chips con "(19)" en otro estilo y dos botones de estilos distintos.
- Filas de ~63px para datos de un renglón; fecha y día de la semana en columnas separadas.
- 390: 5 renglones sueltos por feriado (~5500px de página); la barra se parte en 4 renglones.

### /not-found (migrada)
- Título repetido en la barra y en el cuerpo; bloque pegado arriba sin centrado vertical; botón "Ir al inicio" chico.

### /change-password (migrada)
- Tarjeta de 560px pegada a la izquierda de la columna de 1200px (ni centrada ni de ancho completo); sin título; ayuda diminuta; sin ícono de ojo; sin volver.

### /projects (Proyectos, migrada)
- Chips, selector de vista y buscador fuera de tarjetas, mientras que en /people y /clients el buscador va dentro de la tarjeta de la tabla.
- Buscador de ~600px que termina a la mitad, hueco hasta "Nuevo proyecto"; separador vertical suelto.
- Tarjetas sin chip RAG con el título 8px más arriba que las vecinas; horas y responsable en 12px gris; INT-QRM sin barra cambia la altura interna.
- 390: placeholder del buscador cortado; chips en 3 filas desparejas con el separador colgando; "Nuevo proyecto" a la izquierda.

### /projects/{id} (Ficha de proyecto)
- El nombre aparece dos veces (barra y tarjeta de cabecera) con distinta tipografía.
- "General" y "Descripción" con alturas distintas (270 contra 150px); "Eliminar proyecto" como enlace rojo suelto dentro de "Descripción".
- Metadato con separadores mezclados ("·" y " - "); barra de pestañas blanca a todo el ancho con ~500px vacíos.
- 1366: el valor de "Contrato" se parte y arranca 4px más a la izquierda que los demás.
- 390: título cortado; pestañas cortadas ("ASIGI"); chip "Ámbar" solo en otra línea; valores de "General" sin columna común.

### /people (Personas)
- Chips de 30px y selects "Equipo"/"Rol" de 55px sin etiqueta flotante, no centrados entre sí; 1366: "Rol" baja solo a otra línea de 1090px.
- Tres niveles de contenedor: filtros y pestañas afuera, buscador y "Nueva persona" dentro de la tarjeta.
- Columna Rol con punto alineado a la primera línea y seniority sin sangría; "Equipos" como chip y el resto texto plano.
- 390: 6 pares etiqueta/valor por persona sin separación (~5200px); teléfono partido en 3 renglones; paginado en 2 renglones; select de orden suelto.

### /people/{id} (Ficha de persona)
- "Editar" (relleno 36px) y "Cambiar foto" (contorno 30px) apilados con anchos distintos, sin centrar con el avatar.
- Nombre repetido en la barra y en la tarjeta; subtítulo "Ficha de la persona" sin valor.
- El badge "1" de la pestaña EQUIPOS se monta sobre el texto; separaciones irregulares entre las 6 pestañas.
- 390: título cortado; "Editar" y "Cambiar foto" desalineados; "Fecha de nacimiento-" pegado; valores sin columna común; pestañas cortadas.

### /clients (Clientes)
- Chips de filtro fuera de la tarjeta y buscador dentro (como /people); con 3 filas queda toda la pantalla vacía debajo.
- Números a la derecha (en /settings/activity-types van a la izquierda).
- 390: CUIT y nombre partidos; sin separación entre registros; buscador más angosto que la tarjeta; "Nuevo cliente" a la izquierda; paginado en 2 renglones.

### /clients/{id} (Ficha de cliente)
- Formulario de ~790px en una columna de 1110px con la franja derecha vacía; no usa el esquema de dos tarjetas de las fichas de proyecto y persona.
- Ficha editable con "Guardar" dentro de la tarjeta, mientras proyecto y persona son de solo lectura con "Editar" en la cabecera.
- "Eliminar" como enlace rojo sin ícono abajo a la izquierda; KPI con y sin texto secundario.
- Drawer "Nuevo contacto" con "Cerrar" en vez de "Cancelar".
- 390: título y pestañas cortados; 3 KPI apiladas de 110 a 135px para tres números.

### /wall (Muro)
- Admin: "Publicar" baja solo a una segunda línea bajo la barra del compositor; en colaborador va en la misma línea.
- Tres columnas con "Fijados" como tarjeta de 230x120px sola y todo vacío debajo.
- "1 comentarios"; títulos de publicaciones en otra tipografía.
- El mismo autor cambia de color de avatar entre 1920 y 1366, y el avatar del muro no coincide con el de la barra.
- El menú de tres puntos falta en algunas publicaciones y corre la cabecera.
- 390: ~450px de canales antes de la primera publicación; "En vivo" y nombres partidos; select y "Publicar" en filas distintas sin alinear.

### /profile (Mi perfil, migrada)
- Avatar de 80px ~10px más abajo que el bloque de nombre; valores de "Datos laborales" corridos 6px.
- Códigos de proyecto en negrita y otra tipografía, más grandes que los títulos de tarjeta.
- Ayuda "Lo cambia un administrador." de 11px; el correo parece editable aunque no lo es.
- Columnas de alturas muy distintas (575 contra 260 + 260px).

### /profile/notifications (Preferencias de avisos)
- Claves sin traducir: "Absences.Requested", "Hours.Submitted", "inventory.renewalSoon", "Absences.Decided", "Hours.Rejected", "Wall.Comment"; esas filas sin descripción quedan más bajas.
- El interruptor de "Resumen diario por correo" no alinea con la columna "POR CORREO" (~17px).
- "Guardar" suelto fuera de las tarjetas.
- 390: la tabla se sale por la derecha; cabeceras partidas.

### /settings/boards (Tableros)
- El drawer dice "Historial de" (falta el nombre de la conexión).
- 3 KPI en una fila pensada para 4 (~280px vacíos); "1 activas".
- Acciones de la tarjeta de conexión partidas en 2 renglones ("Editar" sola); "Sincronizar ahora" azul y el resto negro.
- Tarjeta de 360px sola con todo el ancho vacío; "Conexiones" como texto plano sin tarjeta y 3 botones que parecen navegación.
- 390: subtítulo de 6 renglones sobre la primera KPI; URL partida con una letra sola; KPI apiladas de ~420px.

### /settings/boards/{id}/links (Vínculos del tablero)
- Título en otra tipografía; dos botones "Nuevo vínculo" a la vez (barra y estado vacío).
- Estado vacío flotando sin tarjeta y sin centrado vertical; aviso azul a todo el ancho con una línea corta.
- 390: "Nuevo vínculo" solo a la izquierda en otra fila.

### /settings/boards/internal-tasks (Tareas internas)
- "Proyecto" (autocompletar de 52px sin etiqueta flotante) y "Estado" (select de 38px con etiqueta) con alturas y estilos distintos.
- "Nueva tarea" deshabilitado arriba a la derecha con ~330px vacíos al medio; estado vacío sin tarjeta ni centrado.
- 390: subtítulo de 6 renglones sobre la tarjeta de filtros; "Estado" y "Nueva tarea" con alturas distintas.

### /settings/activity-types (Tipos de actividad)
- La columna "Cargas" cambia entre capturas (Capacitación 59 y Reunión 358 a 1920, al revés a 1366): parece que los conteos se asignan a la fila equivocada.
- "Cargas" a la izquierda; tacho sin cabecera, casi invisible; no hay forma visible de editar.
- "Mostrar inactivos" fuera de la tarjeta y no centrado con "Nuevo tipo"; ~300px vacíos entre columnas.
- 390: 6 renglones por tipo (uno vacío solo para el tacho); punto de color separado del nombre.
### /reports (Reportes)
- 1920: la fila de KPI (4 tarjetas) y la de accesos (5 tarjetas) no terminan en el mismo borde derecho; queda un hueco a la derecha de los KPI.
- KPI angostos: "ARS -11.854.929" parte moneda y número en dos renglones (1920 y 1366); el tamaño del valor cambia respecto de otras pantallas.
- Subtítulos de los KPI en 2 renglones con interlineado grande: las 4 tarjetas quedan con alturas de contenido distintas y el valor no se alinea entre ellas.
- Tarjetas de acceso: el ícono al lado del título deja la columna de texto muy angosta ("Horas, ocupación, / horas extra y / consumo de / contratos"); alturas desparejas.
- "Resumen de Dic 2026" y "Reportes" son textos de 16px sueltos fuera de una tarjeta, sin estilo de sección común; "Dic" con mayúscula abreviada.
- Colaborador sin permiso: la barra superior dice "Quorum" en vez del título; el bloque (candado, texto, botón) queda arriba, no centrado verticalmente; "Ir al inicio" con otro tamaño y radio.
- 390: el título queda cortado arriba de la barra y el subtítulo ocupa 3 renglones y desborda la barra.

### /reports/hours (Reportes de horas)
- Pestañas en mayúsculas dentro de una tira blanca separada de la tarjeta de contenido (16px entre ambas), parecen sueltas.
- Filtros con estilos y alturas mezclados: rango outlined con etiqueta (40px), grupo "Este mes / Mes anterior" de 32px con borde negro, selects filled sin etiqueta, "Persona" de 56px desalineado.
- 1366: "Persona" baja solo a un tercer renglón casi vacío.
- El rango de fechas corta el año ("01/12/202€").
- Excel arriba a la derecha, separado de los filtros, con otra altura (36px).
- Los 2 KPI ocupan media fila y dejan un hueco; alturas de contenido distintas.
- Tabla sin el estilo de cabecera; "Del total" con cabecera a la izquierda y valor a la derecha.
- 390: falta el título (solo se ve el subtítulo de 5 renglones); pestañas cortadas con flechas; la tabla desborda ("Del t", porcentajes cortados, "E-/commerce" partido); filtros apilados con anchos distintos.

### /reports/costs (Costos)
- Pestañas en mayúsculas, en una tira separada de la tarjeta.
- Filtros mezclados (outlined con etiqueta, grupo con borde negro, filled sin etiqueta, "Persona" de 56px sola en una segunda fila con Excel en la otra punta).
- 1920: KPI parten "ARS / 20.683.929"; las tres tarjetas cubren el 60% del ancho.
- Tabla de 26 filas sin paginado ni totales; cabecera sin el estilo; "Costo (ARS)" pone la moneda en la cabecera y "Costo hora promedio" no.
- Nombres de persona repetidos fila por fila, sin agrupar.
- 390: título cortado, subtítulo en 3 renglones, pestaña "COSTOS OPERATIVOS" cortada; la tabla desborda (valores cortados, "Costo (ARS)" no se ve); nombres en 3 o 4 renglones; Desde y Hasta a medio ancho.

### /reports/profitability (Rentabilidad)
- Sin pestañas, a diferencia de Horas y Costos; filtros, KPI y gráfico en una tarjeta y la tabla en otra: estructura distinta del resto de los reportes.
- Filtros: "Cliente" filled sin etiqueta junto a "Agrupar por" outlined; "Proyecto" solo en una segunda fila con otro ancho.
- 1920: KPI parten "ARS / 45.144.000"; alturas internas desparejas ("Costo total" con 3 renglones de detalle, los demás vacíos); hueco a la derecha.
- Gráfico: el eje derecho solo muestra "100 %" y "0 %"; la línea de margen no muestra negativos; los ejes no comparten la grilla; leyenda lejos. 390: el gráfico queda en 300x90px con ejes ilegibles.
- Tabla: chip circular con "-" en "Margen %" que parece un botón vacío; márgenes positivos sin verde; total en negro; chips de porcentaje con otro estilo que los RAG; fila Total sin fondo; chevrons sin cabecera pegados al borde.
- 390: título truncado "Rentabil..." y cortado; la tabla desborda (solo Proyecto, Horas y Venta); nombres en 4 renglones; Excel suelto a la izquierda.

### /reports/rag (Estado RAG)
- Los KPI Verde, Ámbar y Rojo muestran un círculo gris en vez del color: pierden el significado.
- Los KPI van fuera de la tarjeta principal y a 1920 no cubren todo el ancho.
- Filtros: buscador gris de 36px junto a selects de 40px; 1366: "Estado del proyecto" baja solo a otra fila de 600px.
- Excel solo en su propia fila, separado de los filtros.
- Chips de filtro grises planos con "Todos" casi negro: estilo que no se repite en otra pantalla.
- Columna RAG apila chip y fecha: filas de alturas distintas; el chip no queda centrado verticalmente.
- "Últimas semanas" vacía en filas sin datos mientras Cliente usa "-".
- 390: título truncado; 4 KPI apilados de 110px cada uno para un dígito; la tabla solo muestra Proyecto, Cliente y Gestor (RAG, Tendencia y Últimas semanas fuera de la vista).

### /reports/rag/{id} (Reporte RAG del proyecto)
- Tira de unas 26 semanas grises sin etiqueta y solo 4 con color, pegada al selector, sin título; "Sin guardar" como chip suelto arriba a la derecha.
- Redundancia entre "Semana del 14/12/2026" con flechas y "Ir a la semana" con la misma fecha.
- "Estado general" y "Estado calculado" cubren 450px a la izquierda y dejan vacío el resto.
- Tabla: subtítulo que repite el título ("Margen / Margen"); "Items vencidos" sin tilde y "Ítems vencidos" con tilde.
- Columna Estado mezcla chips (automáticos) con selects de 40px (manuales).
- Resumen, Logros, Riesgos y Próximos pasos en una tarjeta sin título; 1366: "Próximos pasos" solo en otra fila.
- Interruptor "Ajustar el estado general" suelto con texto de 16px; Guardar borrador y Publicar lejos del contexto.
- 390: título truncado; tabla de factores desborda (chips "Án", "Ro"); "+22,0 / pp" partido; la tira de semanas en 3 renglones; "Guardar borrador" en 2 renglones más alto que Publicar.

### /reports/service-report (Planilla de servicio)
- El estado vacío va dentro de la tarjeta de filtros, arriba; abajo queda el 60% vacío y no está centrado verticalmente.
- "Elegí un contrato" repite la descripción; ícono gris grande distinto del resto.
- Filtros: Contrato filled sin etiqueta, Mes outlined con etiqueta, anchos distintos y 450px vacíos en la fila.
- No hay acción visible (generar, exportar, enviar).
- 390: título truncado y cortado; Mes a medio ancho y Contrato a ancho completo.

### /settings/rag (Factores RAG)
- El drawer "Nuevo factor" cerrado se dibuja a la derecha (página de 2670px a 1920).
- El texto de ayuda va gris y suelto en la misma línea que "Nuevo factor", sin estilo de nota.
- Tabla: "Umbrales" angosta parte "Ámbar 10 · Rojo / 25"; "Tipo" parte "Consumo del / contrato"; descripciones en 11px gris, más chicas que el resto de las tablas.
- "Items vencidos" sin tilde en el título y con tilde en Tipo.
- Borrar en gris sin tooltip y sin cabecera de acciones; chip "Activo" outlined verde con otro estilo que otras pantallas.
- 390: título truncado; la tabla desborda (Peso, Estado y borrar no se ven); descripciones en 6 a 8 renglones; "Nuevo factor" a la derecha debajo del texto.

### /feedback (Feedback)
- A 1920 las 3 KPI ocupan ~860px y dejan un hueco; pestañas y tabla sí ocupan todo el ancho: bordes derechos distintos.
- "Ver mi evolución" suelto en una fila propia a la derecha, fuera de la tarjeta.
- Filtros repartidos: chips de estado fuera de la tarjeta, buscador y "Ciclo" dentro; buscador gris relleno y "Ciclo" con borde, con alturas y líneas base distintas.
- Chip activo "Todos" casi negro, ajeno a la paleta.
- Cabeceras "PROMEDIO" (derecha) y "COMPARTIDA" (izquierda) pegadas; hueco grande entre ESTADO y PROMEDIO.
- Colaborador: la pestaña "MIS EVALUACIONES" sola en una barra blanca de ancho completo.
- 1366: el título de la primera KPI en 2 renglones desalinea su número.
- 390: KPI de ancho completo (~450px para tres números); pestañas con flechas; buscador cortado; select de orden vacío sin etiqueta.

### /feedback/reviews/{id} (Evaluación)
- Cabecera: "Evaluador" a la izquierda y "Período", "Promedio" y el chip a la derecha con un hueco enorme; etiquetas y valores sin línea base común.
- Promedio vacío como "-" en negrita; "Ver historial" como enlace suelto.
- Fortalezas, Áreas de mejora y Objetivos apilados sin separación; títulos casi del tamaño del cuerpo.
- Conversación: "Enviar" arriba a la derecha del área de texto, deshabilitado en gris.
- 390: título truncado sin el nombre de la persona; comentario a medio ancho con "Enviar" al costado.

### /feedback/people/{id} (Historial de la persona)
- Tabla de categorías mínima, con otro estilo; "Evaluación anual 2026" en la cabecera a la derecha.
- Promedio general "-" suelto; "Escala: 1 Deficiente..." suelto fuera de tarjetas en 12px; "Evaluaciones" como línea suelta.
- Tarjeta de evaluación de ~275px que parte el título; todo arriba a la izquierda y el resto en blanco.

### /incidents (Incidencias)
- 4 KPI en una grilla de 5: hueco a la derecha; alturas internas desiguales.
- "Solo las que reporté" suelto fuera de la tarjeta, en la fila de filtros.
- Buscador de ~280px que corta el texto; tres estilos de campo en la misma fila.
- "FECHA DEL HECHO" en 2 renglones; nombres partidos; el candado de la fila privada desalinea el título.
- Chips de severidad con punto y de estado sin punto.
- Colaborador: la tabla vacía conserva la cabecera sobre el estado vacío.
- 390: 4 KPI de ancho completo; filtros en 2 renglones con el interruptor mezclado; "Reportar incidencia" a la izquierda; select de orden vacío; registros sin separación; paginado partido.

### /inventory (Inventario)
- "Costo del mes" parte "ARS" y el importe en 2 renglones y es más alta; "Renovaciones próximas" también: números a distintas alturas.
- La pestaña "MIS EQUIPOS" duplica el ítem del menú.
- Chips de estado fuera de la tarjeta y "Tipo" dentro; buscador cortado; hueco grande entre buscador y "Tipo".
- "Compra" junta la fecha con el importe en gris chico (debería ser una columna numérica); "Asignado a" con dos tamaños de letra; "-" sueltos.
- 390: 7 filas sin separación por activo (~4600px); pestaña "SUSC" cortada; "Nuevo activo" a la izquierda.

### /inventory/assets/{id} (Activo)
- Dos columnas desbalanceadas: izquierda ~760px, "Línea de tiempo" ~120px con un vacío enorme debajo.
- La tabla de asignaciones queda fuera de la tarjeta "Quién lo tiene", con cabecera sin el estilo estándar.
- Datos en una lista vertical de 7 pares que desperdicia ancho a 1920.
- "Registrar devolución", "Cambiar estado" y "Editar" con tres estilos distintos y dentro de una tarjeta, no en la cabecera.
- "Agregar una nota" y "Agregar" con alturas distintas; valor residual "ARS 400.000,08" (redondeo).
- 390: botones partidos en dos filas; texto del campo cortado.

### /inventory/my-equipment (Mis equipos)
- Admin: estado vacío flotando arriba sin tarjeta ni centrado; "Inventario" y "Mis equipos" activos a la vez en el menú.
- Colaborador: tarjetas de ~275px que parten el título; ícono centrado en una y arriba en otra; número de serie en 15px y fecha en 12px.
- "Equipos" y "Suscripciones de software" sueltos fuera de tarjetas; texto final "Si algo no coincide..." suelto; la tarjeta de suscripción con otra estructura.

### /settings (Configuración)
- 10 botones planos con ícono y título, sin descripción; todo arriba y el resto vacío.
- 1366: títulos en 2 renglones y tarjetas de alturas distintas en la misma fila.
- Texto en negrita de 17px, más grande que los títulos de sección de otras pantallas.
- 390: lista de 10 tarjetas de ancho completo (~1800px) sin agrupar.

### /settings/company (Empresa, migrada)
- "8.00" y "24.00" con punto decimal y flechas nativas del campo numérico.
- 1920: grilla de 3 columnas de 260px en una tarjeta de 1150px (un tercio vacío); "Zona horaria" cortada.
- Etiquetas de dos alturas en la misma fila (vacío contra con valor); títulos de sección de 16px y "Días hábiles" de 14px normal.
- Interruptores sangrados ~10px; "Guardar" abajo a la derecha lejos del contenido.

### /settings/users (Usuarios y roles)
- "Todos/Activos/Inactivos" fuera de la tarjeta, entre pestañas y tabla.
- "Último ingreso" con "-" casi siempre; espacios desparejos entre columnas; nombre y correo con dos tamaños.
- 390: vista apilada sin etiquetas (5 valores alineados a la derecha sin decir qué son); sin separación entre usuarios; buscador cortado.

### /settings/mail (Correo)
- 1920: primera fila con 3 campos y un hueco, segunda con 4; 1366: "Contraseña" sola en una tercera fila.
- "Puerto" con flechas; "Usar TLS" suelto entre filas.
- "Enviar prueba a" de 40px contra 56px del resto, lejos de sus botones; "Guardar" y "Enviar correo de prueba" sin centro vertical común.
- Formulario sin título y "Cola de envío" con título fuera de la tarjeta.
- Estado vacío de la cola "Sin resultados / No hay registros que coincidan con la búsqueda" sin haber buscado.
- 390: botones apilados a la derecha con anchos distintos.

### /settings/exchange-rates (Cotizaciones)
- Barra de la tabla solo con botones a la derecha y franja vacía a la izquierda.
- "COTIZACIÓN" a la derecha pegada a "ORIGEN" con un hueco enorme después de "MONEDA".
- Estado vacío genérico que no invita a "Actualizar ahora".
- 390: "Actualizar ahora" a la derecha y "Carga manual" a la izquierda en otra fila; select de orden suelto.

### /settings/audit (Auditoría)
- Buscador de ~345px, "Acción" (~190px) y "Período" (~250px) con huecos irregulares; "Acción" es texto libre en vez de selector.
- Chip "auth.login" sin traducir; entidad como "UserSession #01a2806b" (nombre técnico y id crudo).
- 390: vista apilada sin etiquetas; separaciones irregulares entre registros; buscador cortado.

## Lotes de migración

La receta y los cuatro lotes por módulo están en la guía de migración entregada con esta auditoría (ver `docs/DISENO-UI.md`, sección
"Componentes de layout", para los componentes). Ya migradas: shell, acceso, cambio de contraseña, página no encontrada, Mi perfil,
Empresa y Proyectos.
