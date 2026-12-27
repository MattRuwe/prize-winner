// Winter holidays' shape on the name board: glass ornaments hanging under a string of lights (nameboard.js, CAP-07).
window.nameboard.shapes['winter-holidays'] = {
    width: 123, narrow: 107, height: 123, rise: 15, gap: 2, padX: 6, padY: 8, font: 28, variants: 5, order: 'reading', round: true,
    // Below the lights, and down to the snow.
    region: area => ({ x: area.x + 12, y: area.y + 48, width: area.width - 24, height: area.height - 56, top: 0, bottom: 0 }),
};
