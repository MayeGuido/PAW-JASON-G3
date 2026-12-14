// Avisos en tiempo real con SignalR (hub /hubs/live).
// Cuando alguien agrega, importa o elimina una fuente, todas las pantallas abiertas se enteran
// sin recargar: sale un aviso abajo y, si está abierto el Mapa, el globo se actualiza solo.
(function () {
    if (!window.signalR) {
        return;
    }

    var MESSAGE_MS = 9000;
    var box = null;

    function escapeHtml(text) {
        var div = document.createElement('div');
        div.textContent = text == null ? '' : String(text);
        return div.innerHTML;
    }

    function place(source) {
        return [source.city, source.country].filter(Boolean).join(', ');
    }

    // Contenedor de los avisos. role="status" para que los lectores de pantalla también los lean
    function toastBox() {
        if (!box) {
            box = document.createElement('div');
            box.className = 'jx-live';
            box.setAttribute('role', 'status');
            box.setAttribute('aria-live', 'polite');
            document.body.appendChild(box);
        }
        return box;
    }

    function toast(html) {
        var item = document.createElement('div');
        item.className = 'jx-live-toast';
        item.innerHTML = '<span class="jx-live-pulse" aria-hidden="true"></span><div>' + html + '</div>' +
            '<button type="button" class="jx-live-close" aria-label="Cerrar aviso">×</button>';
        item.querySelector('.jx-live-close').addEventListener('click', function () { item.remove(); });
        toastBox().appendChild(item);
        window.setTimeout(function () { item.classList.add('out'); }, MESSAGE_MS);
        window.setTimeout(function () { item.remove(); }, MESSAGE_MS + 400);
    }

    var connection = new window.signalR.HubConnectionBuilder()
        .withUrl('/hubs/live')
        .withAutomaticReconnect()
        .build();

    connection.on('sourcesAdded', function (data) {
        var onMap = !!(window.JasonGlobe && window.JasonGlobe.addSources);
        if (onMap) {
            window.JasonGlobe.addSources(data.sources);
        }

        data.sources.forEach(function (source) {
            var origin = source.importedFrom ? ' (importada de ' + escapeHtml(source.importedFrom) + ')' : '';
            var where = source.found ? ' desde <b>' + escapeHtml(place(source)) + '</b>' : '';
            var link = !onMap && source.sourceId
                ? ' <a href="/Map?source=' + source.sourceId + '&nueva=true">Verla llegar al globo</a>'
                : '';
            toast('<b>' + escapeHtml(data.by) + '</b> agregó <b>' + escapeHtml(source.name) + '</b>' + origin + where + '.' + link);
        });
    });

    connection.on('sourceRemoved', function (data) {
        if (window.JasonGlobe && window.JasonGlobe.removeSource) {
            window.JasonGlobe.removeSource(data.sourceId);
        }
        toast('<b>' + escapeHtml(data.by) + '</b> eliminó la fuente <b>' + escapeHtml(data.name || '#' + data.sourceId) + '</b>.');
    });

    // Si la conexión falla, la página funciona igual: solo no llegan avisos en vivo
    connection.start().catch(function () { });
})();
