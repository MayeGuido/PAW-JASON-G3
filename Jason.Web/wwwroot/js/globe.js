// Elemento sorpresa: globo 3D con las fuentes (librería globe.gl, hecha sobre three.js).
// Cada fuente es un punto donde está su servidor y un arco la une con Costa Rica.
// Expone window.JasonGlobe para que los comandos de voz puedan girar el globo y hacer el recorrido.
(function () {
    var container = document.getElementById('jx-globe');
    var dataTag = document.getElementById('jx-map-data');
    if (!container || !dataTag) {
        return;
    }

    // Desde aquí "llega" el contenido: San José, Costa Rica
    var HOME = { lat: 9.93, lng: -84.08, name: 'Jason (Costa Rica)' };
    // Amarillo: fuentes de nuestro Admin. Verde: importadas del archivo de otro grupo
    var COLORS = {
        point: '#ffc93c',
        imported: '#3ddc97',
        selected: '#ff6b4a',
        home: '#4d6bff',
        arc: ['rgba(255, 201, 60, 0.9)', 'rgba(77, 107, 255, 0.9)'],
        arcImported: ['rgba(61, 220, 151, 0.95)', 'rgba(77, 107, 255, 0.9)']
    };
    var TOUR_STEP_MS = 7000;

    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var allPoints = JSON.parse(dataTag.textContent || '[]');
    var points = allPoints.filter(function (p) { return p.found && p.latitude !== null && p.longitude !== null; });
    var detail = document.getElementById('jx-map-detail');
    var tourButton = document.getElementById('jx-map-tour');
    var spinButton = document.getElementById('jx-map-spin');

    var globe = null;
    var selected = null;
    var tourTimer = null;
    var tourIndex = 0;

    // ?source=3 abre el globo en esa fuente. &nueva=true: se acaba de agregar y se anima su llegada
    var focusId = Number(container.getAttribute('data-focus')) || null;
    var isNew = container.getAttribute('data-new') === '1';

    // Varias fuentes pueden estar en el mismo servidor (por ejemplo Amazon en Virginia):
    // se corren un poquito para que no queden una encima de la otra
    var seen = {};
    function placePoint(p) {
        var key = p.latitude.toFixed(1) + ',' + p.longitude.toFixed(1);
        var n = seen[key] || 0;
        seen[key] = n + 1;
        p.lat = p.latitude + n * 1.4;
        p.lng = p.longitude + n * 1.4;
    }
    points.forEach(placePoint);

    // ---------- Textos ----------

    function place(p) {
        return [p.city, p.country].filter(Boolean).join(', ');
    }

    // Distancia en línea recta desde Costa Rica (fórmula del haversine)
    function distanceKm(p) {
        var rad = Math.PI / 180;
        var dLat = (p.latitude - HOME.lat) * rad;
        var dLng = (p.longitude - HOME.lng) * rad;
        var a = Math.sin(dLat / 2) * Math.sin(dLat / 2) +
            Math.cos(HOME.lat * rad) * Math.cos(p.latitude * rad) * Math.sin(dLng / 2) * Math.sin(dLng / 2);
        return Math.round(6371 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a)));
    }

    // El contenido viene de APIs externas: solo se enlazan direcciones http o https
    function safeUrl(url) {
        return /^https?:\/\//i.test(url || '') ? url : null;
    }

    function pointColor(d) {
        if (d === selected) {
            return COLORS.selected;
        }
        if (d.home) {
            return COLORS.home;
        }
        return d.importedFrom ? COLORS.imported : COLORS.point;
    }

    function escapeHtml(text) {
        var div = document.createElement('div');
        div.textContent = text == null ? '' : String(text);
        return div.innerHTML;
    }

    var mediaNames = { text: 'Texto', image: 'Imagen', gif: 'GIF', video: 'Video', audio: 'Audio' };

    function renderDetail(p) {
        if (!detail) {
            return;
        }

        var items = p.items.map(function (item) {
            var title = escapeHtml(item.title || 'Sin título');
            var url = safeUrl(item.url);
            var thumbnail = safeUrl(item.thumbnail);
            var link = url ? '<a href="' + escapeHtml(url) + '" target="_blank" rel="noopener noreferrer">' + title + '</a>' : title;
            var thumb = thumbnail ? '<img src="' + escapeHtml(thumbnail) + '" alt="" loading="lazy" referrerpolicy="no-referrer" />' : '<span class="jx-map-item-blank" aria-hidden="true"></span>';
            var date = new Date(item.createdAt).toLocaleDateString('es-CR', { day: 'numeric', month: 'short', year: 'numeric' });
            return '<li class="jx-map-item">' + thumb + '<div><span class="jx-map-item-type">' + (mediaNames[item.mediaType] || item.mediaType) +
                ' · ' + date + '</span>' + link + '</div></li>';
        }).join('');

        detail.innerHTML =
            (p.fresh ? '<span class="jx-map-new">Nueva fuente</span>' : '') +
            '<p class="jx-eyebrow">' + escapeHtml(place(p)) + '</p>' +
            '<h2>' + escapeHtml(p.name) + '</h2>' +
            (p.importedFrom ? '<span class="jx-map-tag">Importada de ' + escapeHtml(p.importedFrom) + '</span>' : '') +
            '<p class="jx-map-meta"><span>' + escapeHtml(p.host) + '</span><span>' + distanceKm(p).toLocaleString('es-CR') + ' km de Costa Rica</span></p>' +
            (items
                ? '<p class="jx-map-sub">Lo más reciente (' + p.itemCount + (p.itemCount === 1 ? ' ficha' : ' fichas') + ')</p><ul class="jx-map-items">' + items + '</ul>'
                : '<p class="jx-muted">Esta fuente no trajo fichas en este momento.</p>') +
            '<a class="jx-btn jx-btn-sm jx-map-more" href="/Content?tab=feed&source=' + p.sourceId + '">Ver todas sus fichas</a>';
    }

    function markList(p) {
        document.querySelectorAll('.jx-map-source').forEach(function (button) {
            var on = p && Number(button.getAttribute('data-source-id')) === p.sourceId;
            button.classList.toggle('on', on);
            button.setAttribute('aria-pressed', on ? 'true' : 'false');
        });
    }

    // ---------- Globo ----------

    function select(p, fly) {
        selected = p;
        renderDetail(p);
        markList(p);

        if (!globe) {
            return;
        }
        setSpin(false);
        globe.pointColor(pointColor);
        // La fuente recién agregada tiene una onda más grande
        globe.ringMaxRadius(p.fresh ? 9 : 5);
        globe.ringsData([p]);
        if (fly !== false) {
            globe.pointOfView({ lat: p.lat, lng: p.lng, altitude: 1.7 }, reduceMotion ? 0 : 1400);
        }
    }

    function setSpin(on) {
        if (!globe) {
            return;
        }
        globe.controls().autoRotate = on;
        if (spinButton) {
            spinButton.textContent = on ? 'Pausar giro' : 'Girar';
            spinButton.setAttribute('aria-pressed', on ? 'true' : 'false');
        }
    }

    function resize() {
        if (globe) {
            globe.width(container.clientWidth).height(container.clientHeight);
        }
    }

    function hasWebGL() {
        try {
            var canvas = document.createElement('canvas');
            return !!(window.WebGLRenderingContext && (canvas.getContext('webgl') || canvas.getContext('experimental-webgl')));
        } catch (error) {
            return false;
        }
    }

    function buildGlobe() {
        if (typeof window.Globe !== 'function' || !hasWebGL()) {
            document.getElementById('jx-globe-fallback').hidden = false;
            container.hidden = true;
            return;
        }

        globe = window.Globe()(container)
            .backgroundColor('rgba(0,0,0,0)')
            .globeImageUrl('https://cdn.jsdelivr.net/npm/three-globe@2/example/img/earth-night.jpg')
            .bumpImageUrl('https://cdn.jsdelivr.net/npm/three-globe@2/example/img/earth-topology.png')
            .showAtmosphere(true)
            .atmosphereColor('#4d6bff')
            .atmosphereAltitude(0.2)
            // Puntos: las fuentes y Costa Rica
            .pointsData([])
            .pointLat('lat')
            .pointLng('lng')
            .pointAltitude(function (d) { return d.home ? 0.02 : (d.dropping ? 0.9 : 0.06); })
            .pointsTransitionDuration(reduceMotion ? 0 : 1600)
            .pointRadius(function (d) { return d.home ? 0.9 : 0.6; })
            .pointColor(pointColor)
            .pointLabel(function (d) {
                return d.home
                    ? '<div class="jx-globe-tip"><b>' + escapeHtml(d.name) + '</b><span>Aquí llega todo</span></div>'
                    : '<div class="jx-globe-tip"><b>' + escapeHtml(d.name) + '</b><span>' + escapeHtml(place(d)) + '</span>' +
                        (d.importedFrom ? '<span>Importada de ' + escapeHtml(d.importedFrom) + '</span>' : '') + '</div>';
            })
            .onPointClick(function (d) {
                stopTour();
                if (!d.home) {
                    select(d);
                }
            })
            // Arcos: el viaje de la información hasta Costa Rica
            .arcsData([])
            .arcColor(function (d) { return d.source.importedFrom ? COLORS.arcImported : COLORS.arc; })
            .arcAltitudeAutoScale(0.45)
            .arcStroke(0.5)
            .arcDashLength(0.4)
            .arcDashGap(0.25)
            .arcDashAnimateTime(reduceMotion ? 0 : 2600)
            .arcLabel(function (d) { return '<div class="jx-globe-tip"><b>' + escapeHtml(d.source.name) + ' → Costa Rica</b><span>' + distanceKm(d.source).toLocaleString('es-CR') + ' km</span></div>'; })
            .onArcClick(function (d) {
                stopTour();
                select(d.source);
            })
            // Nombres sobre los puntos
            .labelsData([])
            .labelLat('lat')
            .labelLng('lng')
            .labelText('name')
            .labelSize(0.9)
            .labelDotRadius(0)
            .labelAltitude(0.065)
            .labelColor(function () { return 'rgba(255, 255, 255, 0.85)'; })
            .labelResolution(2)
            // Onda alrededor de la fuente elegida
            .ringsData([])
            .ringLat('lat')
            .ringLng('lng')
            .ringColor(function () { return function (t) { return 'rgba(255, 107, 74, ' + (1 - t) + ')'; }; })
            .ringMaxRadius(5)
            .ringPropagationSpeed(3)
            .ringRepeatPeriod(900);

        refreshGlobe();
        globe.controls().autoRotateSpeed = 0.45;
        globe.controls().enableZoom = true;
        setSpin(!reduceMotion);
        globe.pointOfView({ lat: 20, lng: -60, altitude: 2.7 }, 0);

        resize();
        window.addEventListener('resize', resize);
    }

    // Vuelve a dibujar puntos, arcos y nombres (al cargar y cuando llega o se va una fuente en vivo)
    var home = { lat: HOME.lat, lng: HOME.lng, name: HOME.name, home: true };
    function refreshGlobe() {
        if (!globe) {
            return;
        }
        globe.pointsData(points.concat([home]));
        globe.arcsData(points.map(function (p) {
            return { startLat: p.lat, startLng: p.lng, endLat: HOME.lat, endLng: HOME.lng, source: p };
        }));
        globe.labelsData(points);
    }

    // La fuente nueva "cae" desde el espacio hasta su lugar
    function dropIn(p) {
        p.fresh = true;
        if (!globe || reduceMotion) {
            return;
        }
        p.dropping = true;
        refreshGlobe();
        window.setTimeout(function () {
            p.dropping = false;
            refreshGlobe();
        }, 900);
    }

    // Fuente pedida en la dirección (?source=3). Con &nueva=true se anima su llegada
    function focusOnLoad() {
        var p = points.filter(function (x) { return x.sourceId === focusId; })[0];
        if (!p) {
            return;
        }
        if (isNew) {
            dropIn(p);
        }
        select(p);
    }

    // ---------- Cambios en vivo (js/live.js, SignalR) ----------

    function updateStats() {
        var countries = {};
        points.forEach(function (p) { countries[p.countryCode || p.country] = true; });
        var values = {
            sources: allPoints.length,
            located: points.length,
            countries: Object.keys(countries).length,
            imported: allPoints.filter(function (p) { return p.importedFrom; }).length
        };
        Object.keys(values).forEach(function (key) {
            var cell = document.querySelector('[data-stat="' + key + '"]');
            if (cell) {
                cell.textContent = values[key];
            }
        });
    }

    function addToList(p) {
        var list = document.querySelector('.jx-map-list');
        if (!list) {
            return;
        }
        var item = document.createElement('li');
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'jx-map-source jx-map-source-new';
        button.setAttribute('data-source-id', p.sourceId);
        button.disabled = !p.found;
        button.innerHTML = '<span class="jx-map-source-name">' + escapeHtml(p.name) + '</span>' +
            '<span class="jx-map-source-place">' + escapeHtml(p.found ? place(p) : 'Sin ubicar') + '</span>' +
            (p.importedFrom ? '<span class="jx-map-tag">Importada de ' + escapeHtml(p.importedFrom) + '</span>' : '');
        button.addEventListener('click', onListClick);
        item.appendChild(button);
        list.insertBefore(item, list.firstChild);
    }

    function addSources(sources) {
        // Si el mapa estaba vacío no hay lista ni globo armado: se recarga y listo
        if (!document.querySelector('.jx-map-list')) {
            window.location.reload();
            return;
        }

        var last = null;
        sources.forEach(function (source) {
            var exists = allPoints.some(function (x) { return x.sourceId === source.sourceId; });
            if (exists || !source.sourceId) {
                return;
            }
            var p = {
                sourceId: source.sourceId, name: source.name, host: source.host, found: source.found,
                country: source.country, countryCode: source.countryCode, city: source.city,
                latitude: source.latitude, longitude: source.longitude, importedFrom: source.importedFrom,
                itemCount: 0, items: []
            };
            allPoints.push(p);
            addToList(p);
            if (p.found && p.latitude !== null && p.longitude !== null) {
                placePoint(p);
                points.push(p);
                dropIn(p);
                last = p;
            }
        });

        refreshGlobe();
        updateStats();
        if (last) {
            stopTour();
            select(last);
        }
    }

    function removeSource(sourceId) {
        allPoints = allPoints.filter(function (p) { return p.sourceId !== sourceId; });
        points = points.filter(function (p) { return p.sourceId !== sourceId; });

        var button = document.querySelector('.jx-map-source[data-source-id="' + sourceId + '"]');
        if (button) {
            button.parentNode.remove();
        }
        if (selected && selected.sourceId === sourceId) {
            selected = null;
            if (globe) {
                globe.ringsData([]);
            }
            if (detail) {
                detail.innerHTML = '<p class="jx-eyebrow">Fuente eliminada</p><p class="jx-muted">Elige otra fuente en el globo o en la lista.</p>';
            }
        }
        refreshGlobe();
        updateStats();
    }

    // ---------- Recorrido guiado ----------

    function speak(text) {
        if (!window.speechSynthesis) {
            return;
        }
        window.speechSynthesis.cancel();
        var utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = 'es-ES';
        var voice = window.speechSynthesis.getVoices().filter(function (v) { return v.lang.toLowerCase().indexOf('es') === 0; })[0];
        if (voice) {
            utterance.voice = voice;
        }
        window.speechSynthesis.speak(utterance);
    }

    function narrate(p) {
        var text = p.name + ', desde ' + (place(p) || 'un lugar sin nombre') + ', a ' + distanceKm(p).toLocaleString('es-CR') + ' kilómetros de Costa Rica.';
        if (p.items.length > 0) {
            text += ' Lo más reciente: ' + p.items[0].title + '.';
        }
        speak(text);
    }

    function tourStep() {
        if (points.length === 0) {
            stopTour();
            return;
        }
        var p = points[tourIndex % points.length];
        tourIndex++;
        select(p);
        narrate(p);
    }

    function startTour() {
        if (points.length === 0) {
            return;
        }
        stopTour();
        tourIndex = 0;
        // Avisa a los comandos de voz (js/voice.js) para que dejen de escuchar mientras narra
        document.dispatchEvent(new CustomEvent('jx-globe-tour'));
        tourButton.textContent = 'Detener recorrido';
        tourButton.setAttribute('aria-pressed', 'true');
        tourStep();
        tourTimer = window.setInterval(tourStep, TOUR_STEP_MS);
    }

    function stopTour() {
        if (tourTimer) {
            window.clearInterval(tourTimer);
            tourTimer = null;
        }
        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }
        if (tourButton) {
            tourButton.textContent = 'Recorrido guiado';
            tourButton.setAttribute('aria-pressed', 'false');
        }
    }

    // ---------- Eventos ----------

    function onListClick(event) {
        var id = Number(event.currentTarget.getAttribute('data-source-id'));
        var p = points.filter(function (x) { return x.sourceId === id; })[0];
        if (p) {
            stopTour();
            select(p);
        }
    }

    document.querySelectorAll('.jx-map-source').forEach(function (button) {
        button.addEventListener('click', onListClick);
    });

    if (tourButton) {
        tourButton.addEventListener('click', function () {
            if (tourTimer) {
                stopTour();
            } else {
                startTour();
            }
        });
    }

    if (spinButton) {
        spinButton.addEventListener('click', function () {
            setSpin(!globe.controls().autoRotate);
        });
    }

    window.addEventListener('beforeunload', stopTour);

    buildGlobe();
    if (focusId) {
        focusOnLoad();
    }

    // ---------- Para los comandos de voz ----------

    function normalize(text) {
        return (text || '').toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[^a-z0-9 ]/g, ' ').trim();
    }

    window.JasonGlobe = {
        // "gira a nasa", "llévame a Estados Unidos": busca por nombre de la fuente, país o ciudad
        focus: function (text) {
            var wanted = normalize(text);
            if (!wanted) {
                return null;
            }
            var match = points.filter(function (p) {
                return [p.name, p.country, p.city].some(function (value) {
                    var v = normalize(value);
                    return v && (v.indexOf(wanted) !== -1 || wanted.indexOf(v) !== -1);
                });
            })[0];
            if (match) {
                stopTour();
                select(match);
            }
            return match ? match.name + ', en ' + place(match) : null;
        },
        tour: startTour,
        stop: stopTour,
        addSources: addSources,
        removeSource: removeSource
    };
})();
