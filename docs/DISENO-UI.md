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
- tipografía: h4 600 1.5rem (títulos de página peso 700), h5 600 1.25rem, h6 600 1rem, body1 1rem, body2 .875rem.
- Tema oscuro definido (opcional): fondo #0f1419, paper #1a1f2e, primary #60a5fa, texto #f7fafc/#cbd5e0.

## Shell
- Sidebar fijo 230px, fondo #F8F9FA, no colapsable en desktop (drawer en mobile). Logo arriba (180px). Ítems: padding 8px 12px, gap 12, radio 8, ícono 24px, texto 14px peso 500 #0D141C. Activo = fondo #FFFFFF (sin borde). Hover no activo rgba(255,255,255,.5). Separadores entre grupos. "Cerrar sesión" abajo con translateX(8px) en hover.
- Topbar fijo de 85px, fondo blanco, borde inferior 1px #e5e8f0, padding 16px 24px. Izquierda: botón volver (si aplica) + título (h4 700) + subtítulo (body2 secundario). En Inicio: "Hola, {nombre} 👋". Derecha: campana con badge (warning) que abre popover de notificaciones, avatar 40px con menú (Mi perfil, Cambiar contraseña, Cerrar sesión). Sin breadcrumbs.
- Contenido: max-width 1200px, padding 24px 24px 48px.

## Login
Pantalla partida: izquierda fondo #F8F9FA con formulario maxWidth 550 ("Comenzar ahora" 3.5rem 700 letter-spacing -0.02em; subtítulo 1.25rem #6B7280); derecha panel ilustrado (gradiente azul con ruido y viñeta, logo Quorum), oculto < 768px. Inputs alto 56, radio 8. Botón #3B82F6 hover #2563EB alto 56 peso 600.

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
