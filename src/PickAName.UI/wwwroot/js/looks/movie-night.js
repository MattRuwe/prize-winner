// Movie night's shape on the name board: cinema tickets on the wall between the curtains (nameboard.js, CAP-07).
(function () {
    // How wide a curtain is at the top. The tickets may cover some of it.
    const curtainOf = area => Math.min(110, area.width * 0.1);

    window.nameboard.shapes['movie-night'] = {
        // padX has the stub in it, which no name goes on.
        width: 178, narrow: 166, height: 72, gap: 8, padX: 46, padY: 14, font: 32, variants: 4, order: 'reading', pointer: true,
        region: function (area) {
            const side = curtainOf(area) * 0.25;
            // Below the swags.
            return { x: area.x + side, y: area.y + 48, width: area.width - 2 * side, height: area.height - 58, top: 0, bottom: 0 };
        },
        scene: area => ({ '--curtain': curtainOf(area) }),
    };
})();
