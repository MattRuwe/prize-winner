// Carnival's shape on the name board: rubber ducks on a pond, and a hook that goes from one to the next (nameboard.js, CAP-07).
window.nameboard.shapes['carnival'] = {
    width: 150, narrow: 140, height: 84, band: 28, gap: 8, padX: 22, padY: 12, font: 30, variants: 5, order: 'reading', pointer: true,
    // Below the awning and its bunting.
    region: area => ({ x: area.x + 14, y: area.y + 66, width: area.width - 32, height: area.height - 78, top: 0, bottom: 0 }),
};
