// Globo pequeño de la página de inicio: solo gira y muestra las fuentes con sus arcos.
// El globo completo, con clics y recorrido, está en js/globe.js (pantalla Mapa).
(function () {
    var container = document.getElementById('jx-mini-globe');
    var dataTag = document.getElementById('jx-mini-data');
    if (!container || !dataTag || typeof window.Globe !== 'function') {
        return;
    }

    try {
        var canvas = document.createElement('canvas');
        if (!(canvas.getContext('webgl') || canvas.getContext('experimental-webgl'))) {
            return;
        }
    } catch (error) {
        return;
    }

    var HOME = { lat: 9.93, lng: -84.08 };
    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var points = JSON.parse(dataTag.textContent || '[]');

    var globe = window.Globe()(container)
        .backgroundColor('rgba(0,0,0,0)')
        .globeImageUrl('https://cdn.jsdelivr.net/npm/three-globe@2/example/img/earth-night.jpg')
        .showAtmosphere(true)
        .atmosphereColor('#4d6bff')
        .atmosphereAltitude(0.18)
        .pointsData(points.concat([{ lat: HOME.lat, lng: HOME.lng, home: true }]))
        .pointAltitude(0.03)
        .pointRadius(function (d) { return d.home ? 1.1 : 0.8; })
        .pointColor(function (d) { return d.home ? '#4d6bff' : (d.imported ? '#3ddc97' : '#ffc93c'); })
        .arcsData(points.map(function (p) {
            return { startLat: p.lat, startLng: p.lng, endLat: HOME.lat, endLng: HOME.lng, imported: p.imported };
        }))
        .arcColor(function (d) {
            return d.imported
                ? ['rgba(61, 220, 151, 0.95)', 'rgba(77, 107, 255, 0.9)']
                : ['rgba(255, 201, 60, 0.9)', 'rgba(77, 107, 255, 0.9)'];
        })
        .arcStroke(0.6)
        .arcDashLength(0.4)
        .arcDashGap(0.25)
        .arcDashAnimateTime(reduceMotion ? 0 : 2600)
        .enablePointerInteraction(false);

    // Es una vitrina: gira solo y no se puede arrastrar ni hacer zoom (el clic abre el mapa)
    var controls = globe.controls();
    controls.autoRotate = !reduceMotion;
    controls.autoRotateSpeed = 0.8;
    controls.enableZoom = false;
    controls.enableRotate = false;
    globe.pointOfView({ lat: 25, lng: -80, altitude: 2.2 }, 0);

    function resize() {
        globe.width(container.clientWidth).height(container.clientHeight);
    }

    resize();
    window.addEventListener('resize', resize);
})();
