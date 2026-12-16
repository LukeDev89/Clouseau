// Arranque de Blazor sin scripts en línea (la API manda una CSP sin 'unsafe-inline').
// Se arranca con applicationCulture 'en' y loadAllSatelliteResources para que el cambio de idioma en caliente (es/en) encuentre los
// recursos en inglés; el español es la cultura neutra y se aplica en Program.cs (patrón de Empiria).
Blazor.start({
    applicationCulture: 'en',
    configureRuntime: function (builder) { builder.withConfig({ loadAllSatelliteResources: true }); }
});

window.quorum = {
    descargar: function (nombre, tipo, base64) {
        var link = document.createElement('a');
        link.href = 'data:' + tipo + ';base64,' + base64;
        link.download = nombre;
        link.rel = 'noopener';
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
    }
};
