// Game show's shape on the name board: tiles inside a frame of light bulbs (nameboard.js, CAP-07).
(function () {
    // How deep the frame is.
    const edgeOf = area => Math.min(38, area.width * 0.06);
    // Bulbs sit about 22 pixels apart, a whole number of pairs to each side.
    const bulbs = length => length / Math.max(2, 2 * Math.round(length / 44));

    window.nameboard.shapes['game-show'] = {
        width: 184, narrow: 148, height: 76, gap: 8, padX: 12, padY: 8, font: 28, variants: 3, order: 'reading', blanks: true,
        region: function (area) {
            const edge = edgeOf(area);
            return { x: area.x + edge, y: area.y + edge, width: area.width - 2 * edge, height: area.height - 2 * edge, top: 0, bottom: 0 };
        },
        scene: function (area) {
            const edge = edgeOf(area);
            return { '--edge': edge, '--bulb-x': bulbs(area.width - edge * 0.4), '--bulb-y': bulbs(area.height - edge * 0.4) };
        },
    };
})();
