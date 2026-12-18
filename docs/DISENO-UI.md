# Sistema visual de Quorum (tomado del front de InfinityWizard)

Fuente: E:\Desarrollo\TRABAJO CFO\infinity-wizard-front\infinity-wizard-front-react-main\ (React + MUI v7). Archivos de referencia: src\themes.js, src\components\layout\SidebarLayout.jsx, Header.jsx, PageContainer.jsx, src\components\features\auth\Login\ui\loginStyled.js, src\components\common\*.

En Quorum se implementa con MudBlazor (también Material): MudTheme con estos tokens + CSS propio (wwwroot/css/quorum.css) para lo que MudBlazor no cubre.

## Tokens
- Fuente Inter (400/500/600/700). Botones sin mayúsculas, peso 500.
- primary #2563eb (light #60a5fa, dark #1d4ed8); secondary #6b7280.
- fondos: default #ffffff, main/app #F7FAFC, sidebar #F8F9FA, hover primario #eff6ff, activo primario #dbeafe, vacío #f8f9fa.
- texto: primary #1f2937, secondary #6b7280, tertiary #9ca3af, disabled #94a3b8; texto de navegación #0D141C.
- bordes: #e5e8f0 (header), inputs #E5E7EB (hover/foco #3B82F6), tablas #D0DBE7.
- estados: success #10B981, warning #F59E0B, error #EF4444, info #0288d1. RAG: verde #10B981, ámbar #F59E0B, rojo #EF4444.
- pills de filtro: fondo #293829, hover #233023, texto blanco, radio 20, 13px peso 600.
- radios: base 8, card 12. Sombras: card 0 4px 6px rgba(0,0,0,.1); hover botón 0 4px 12px rgba(37,99,235,.3).
- tipografía: Inter en TODAS las variantes de MudBlazor (QuorumTheme las fija una por una; si no, MudBlazor usa Roboto). Escala: 12 / 13 / 14 / 16 / 18 / 20 / 24px (`--q-fs-xs` a `--q-fs-2xl`); h4 700 1.5rem (título de página), h5 600 1.25rem, h6 600 1rem, subtitle1 600 1rem, subtitle2 600 .875rem, body1 1rem, body2 .875rem, caption .75rem.
- espaciado: múltiplos de 4 (`--q-space-1` 4px a `--q-space-12` 48px); entre bloques de una página 24px (`--q-page-gap`, 16px en el celular).
- Tema oscuro definido (opcional): fondo #0f1419, paper #1a1f2e, primary #60a5fa, texto #f7fafc/#cbd5e0.

## Shell
- Sidebar fijo 230px, fondo #F8F9FA, no colapsable en desktop (drawer en mobile). Logo arriba (180px). Ítems: padding 8px 12px, gap 12, radio 8, ícono 24px, texto 14px peso 500 #0D141C. Activo = fondo #FFFFFF (sin borde). Hover no activo rgba(255,255,255,.5). Separadores entre grupos. "Cerrar sesión" no va en la barra lateral: solo en el menú del avatar.
- Topbar fijo de 85px, fondo blanco, borde inferior 1px #e5e8f0, padding 16px 24px. Izquierda: botón volver (si aplica) + título (h4 700) + subtítulo (body2 secundario). En Inicio: "Hola, {nombre} 👋". Derecha: campana con badge (warning) que abre popover de notificaciones, avatar 40px con menú (Mi perfil, Cambiar contraseña, Cerrar sesión). Sin breadcrumbs.
- Contenido: ancho completo del área (sin columna centrada), padding 24px 32px 48px (16px en el celular). La barra superior lleva además las acciones de la página (QPageHeader Actions) a la derecha del título; en el celular bajan a una segunda fila.

## Login
Pantalla partida: izquierda fondo #F8F9FA con formulario maxWidth 550 ("Comenzar ahora" 3.5rem 700 letter-spacing -0.02em; subtítulo 1.25rem #6B7280); derecha panel ilustrado (gradiente azul con ruido y viñeta, logo Quorum), oculto < 768px. Inputs alto 56, radio 8. Botón primario de la app (#2563eb, hover con la sombra azul) alto 56 peso 600. Todo en Inter (la web la sirve desde `wwwroot/fonts`).

## Patrones
- Tabla: cabecera 12px 600 uppercase letter-spacing .5px color #4F7396 fondo #F8F9FA borde inferior 2px #D0DBE7; celdas 14px 500 #0D141C borde 1px #D0DBE7; acciones por fila con IconButton small en gris. Paginación a la derecha "1-10 de 1.234 · Página X de Y".
- Buscador: fondo #f5f5f5, radio 14, ícono lupa, debounce 300ms.
- Cards: radio 12, borde 1px divider, sombra 0 1px 3px rgba(0,0,0,.06); hover sombra 0 4px 12px rgba(0,0,0,.1) + translateY(-1px). Grilla auto-fill minmax(200px,1fr) gap 16 con toggle grilla/lista.
- KPI: fondo #eeeeee, padding 24, radio 16; título body2 600, valor h4 700, variación verde/roja; hover translateY(-2px).
- Modales: título h5 700 con ícono, X a la derecha, separadores arriba/abajo; acciones Secundario + Primario (minWidth 140). Confirmación: radio 20, max 500, centrado.
- Drawer lateral derecho 750px para detalle/edición.
- Chips small outlined; prioridad como punto de color.
- Toast abajo a la derecha, filled, minWidth 300, 4s.
- Estado vacío: ícono 80px gris, título 18px 600, texto 14px secundario max 400px, padding 80px 24px.
- Carga: spinner 56px centrado; skeletons en tablas.
- Animaciones: fadeIn (translateY 20px, .6s) al entrar páginas, slideIn .3s, transiciones .2s; respetar prefers-reduced-motion.

## Componentes de layout

Toda pantalla se arma con estos componentes (`src/Quorum.Web/Components`) y los tokens de `wwwroot/css/quorum.css` (única hoja con
tokens; el `MudTheme` de `QuorumTheme.cs` repite los colores y la tipografía). Nada de `style=` con márgenes, rellenos, fuentes o anchos
máximos: si falta algo, se agrega una clase a la base, no a la página.

| Componente | Cuándo |
| --- | --- |
| `QPageShell` | Raíz de toda página de `Pages/`. Ancho completo con el padding de la página y 24px entre bloques (no usar `mb-*` entre secciones). `Width="PageWidth.Narrow"` (720px centrado) solo para formularios simples (cambiar contraseña); `Medium` (1080px) para un detalle de una sola columna. |
| `QPageHeader` | Título, subtítulo y volver (en la barra superior) y `Actions` de la página (Nuevo, Exportar, Guardar) a la derecha, centradas verticalmente. El botón primario va último. |
| `QSection` | Tarjeta con encabezado opcional (ícono, `Title`, `Subtitle`, `Actions`). `Flush` cuando adentro va una tabla que llega a los bordes; `Plain` sin tarjeta. Agrupa siempre los bloques de un detalle o de un formulario largo. |
| `QToolbar` | Fila de filtros arriba de una lista: pills, `QSearch`, selects a la izquierda; acciones de la lista (vista grilla/lista, exportar) a la derecha. Se envuelve sola en el celular. |
| `QSearch` | Buscador del diseño (fondo gris, radio 14, lupa, 300 ms). |
| `QTable` | Tabla con paginado del servidor (`Load`), búsqueda y orden. Cabecera 12px 600 #4F7396 sobre #F8F9FA, líneas #D0DBE7, skeletons al cargar, estado vacío. Buscador en la `QToolbar` de la página: `Searchable="false"` y `Search="@_search"` (vuelve a la primera página); después de cambiar otro filtro, `ReloadAsync(firstPage: true)`. |
| `QDataTable` | La misma tabla para datos ya cargados (`Items`, null = cargando), paginado opcional en el cliente. Dentro de una `QSection Flush` usar `Bare`. Columnas: `q-col-actions` (acciones por fila, a la derecha), `q-col-num` (números alineados). Detalle debajo de una fila: `ChildRows` (o filas de la misma lista) con `MudTd Class="q-subrow"` (la primera, además, `q-subrow-first`). |
| `QFormLayout` | Grilla de campos (`Columns` 1 a 3, una columna en el celular) con los botones abajo a la derecha (`Actions`, mínimo 140px). Un campo de fila completa: `<div class="q-form-full">`. |
| `QInfoList` / `QInfoItem` | Datos de solo lectura como filas etiqueta / valor. |
| `QStatGrid` + `QKpi` | Fila de indicadores del mismo alto. `MinWidth` (px, 200 por defecto) y `MobileColumns` (2 en el celular, 1 para montos con moneda). `QKpi IconColor` pinta el ícono (semáforo RAG). |
| `QEmptyState` | Sin datos. `Compact` dentro de una tabla o tarjeta; `Fill` sola en la página (centrada en el alto visible). Acciones como contenido. |
| `QNoPerson` | Sección personal (mis horas, mis equipos, mi perfil) abierta por un usuario que no es una persona (`user.HasPerson()` falso): explica por qué no hay nada y la página no llama a la API. El menú las oculta con `RequiresPerson`. |
| `QLoading` | Cargando. `Fill` sola en la página; `Compact` dentro de una tarjeta. |
| `QAuthHeader` | Título y subtítulo de las pantallas de acceso (`LoginLayout`); `Secondary` para recuperar y restablecer la contraseña. |

Tablas en el celular (QTable y QDataTable, debajo de 960px): cada fila es una tarjeta separada de la siguiente, con la etiqueta
(`DataLabel`) a la izquierda y el valor a la derecha, sin el selector de orden vacío, con la fila de totales visible y la columna de
acciones a la derecha (sin botones no ocupa lugar); el paginado queda en una fila. Pestañas (`MudTabs`) dentro de `QPageShell`: tira sin
fondo con una línea abajo, panel separado 24px; en el celular las pestañas se acomodan en renglones, sin flechas ni íconos. Para apilar
los bloques de un panel con el ritmo de la página: `<div class="q-tab-panel">`. Plurales: `L.Plural(n, "XOneFmt", "XFmt")`
(`PluralExtensions`, número con la cultura actual). Selectores de persona en una barra de filtros: `QPersonPicker Margin="Margin.Dense"`.

Clases de apoyo: `q-columns` (principal + lateral 2:1, una columna debajo de 1100px), `q-columns q-columns--even` (dos iguales),
`q-stack` (columna con el espaciado de la página), `q-list-row` (filas de una lista dentro de una sección), `q-subheading`
(subtítulo dentro de una sección), `q-toolbar-divider`. El CSS propio de una pantalla (`.razor.css`) queda para lo que es solo suyo
(grilla de tarjetas, calendario, gráfico) y usa los tokens `var(--q-...)`; nunca define `font-family`.

Regla de test: `tests/Quorum.UnitTests/Web/LayoutRulesTests.cs` falla si una página no usa `QPageShell` y `QPageHeader` (las de acceso,
`QAuthHeader`), si un `.razor` tiene `style=` con margin, padding, gap, font, line-height, letter-spacing o max-width, o si un CSS que no
es `quorum.css` define la fuente. Los archivos que faltan migrar están en `PendingMigration`; al migrar uno se lo saca de la lista (el test
también falla si un archivo de la lista ya cumple).

Capturas: `$env:QUORUM_UI_CAPTURE="docs/ui-audit/despues"; dotnet test tests/Quorum.UiE2E --filter FullyQualifiedName~UiAudit`
(opcional `$env:QUORUM_UI_CAPTURE_ROUTES="/projects,/clients"`) levanta la API con una empresa de ejemplo (`DemoData`) y guarda cada ruta
como administrador y como colaborador en 1920x1080, 1366x768 y 390x844. La auditoría inicial está en `docs/ui-audit/HALLAZGOS.md`.
