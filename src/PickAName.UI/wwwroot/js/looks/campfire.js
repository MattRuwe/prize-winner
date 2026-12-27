// Campfire's shape on the name board: fireflies over a plate with the name on it, above a fire (nameboard.js, CAP-07).
window.nameboard.shapes['campfire'] = {
    width: 160, narrow: 138, height: 80, band: 26, gap: 8, padX: 18, padY: 12, font: 28, variants: 3, order: 'reading',
    // Down to the fire's logs.
    region: area => ({ x: area.x + 12, y: area.y + 14, width: area.width - 24, height: area.height - 78, top: 0, bottom: 0 }),
};
