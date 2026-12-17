// Arranque de Blazor sin scripts en línea (la API manda una CSP sin 'unsafe-inline').
// Se arranca con applicationCulture 'en' y loadAllSatelliteResources para que el cambio de idioma en caliente (es/en) encuentre los
// recursos en inglés; el español es la cultura neutra y se aplica en Program.cs (patrón de Empiria).
Blazor.start({
    applicationCulture: 'en',
    configureRuntime: function (builder) { builder.withConfig({ loadAllSatelliteResources: true }); }
});

window.quorum = {
    // Saves a file received from the API (name, content type and base64 content).
    download: function (name, type, base64) {
        var link = document.createElement('a');
        link.href = 'data:' + type + ';base64,' + base64;
        link.download = name;
        link.rel = 'noopener';
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
    }
};
