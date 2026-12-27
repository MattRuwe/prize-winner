// Corkboard's shape on the name board: notes and snapshots, and a magnifying glass over one at a time (nameboard.js, CAP-07).
window.nameboard.shapes['corkboard'] = {
    width: 146, narrow: 138, height: 82, band: 26, gap: 11, padX: 16, padY: 10, font: 30, variants: 5, order: 'center', tilt: 3, pointer: true,
    // Inside the frame, with room for the pins.
    region: area => ({ x: area.x + 20, y: area.y + 22, width: area.width - 40, height: area.height - 40, top: 0, bottom: 0 }),
};
