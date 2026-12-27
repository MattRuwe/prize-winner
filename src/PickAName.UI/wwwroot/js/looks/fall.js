// Fall's shape on the name board: big leaves, with the name on the calm middle of each (nameboard.js, CAP-07).
window.nameboard.shapes['fall'] = {
    // padX and band keep the lettering inside the leaf's outline in fall.css.
    width: 160, narrow: 142, height: 104, gap: 4, padX: 46, band: 34, padY: 4, font: 30, variants: 5, order: 'reading',
    // Down to the fallen leaves.
    region: area => ({ x: area.x + 12, y: area.y + 10, width: area.width - 24, height: area.height - 32, top: 0, bottom: 0 }),
};
