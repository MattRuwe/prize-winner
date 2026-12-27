// Halloween's shape on the name board: jack-o'-lanterns with the name between the eyes and the grin (nameboard.js, CAP-07).
window.nameboard.shapes['halloween'] = {
    // Lettering stays clear of the eyes and the grin (band is both) and inside the pumpkin's round sides.
    width: 150, narrow: 134, height: 110, rise: 13, gap: 4, padX: 34, band: 44, padY: 2, font: 30, variants: 4, order: 'reading',
    // Down to the fence.
    region: area => ({ x: area.x + 12, y: area.y + 8, width: area.width - 24, height: area.height - 60, top: 0, bottom: 0 }),
};
