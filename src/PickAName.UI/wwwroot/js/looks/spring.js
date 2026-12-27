// Spring's shape on the name board: flowers, with the name on the plain heart in the middle (nameboard.js, CAP-07).
window.nameboard.shapes['spring'] = {
    // padX is what the petals take, just over the 0.7em each side in spring.css. The rest of each petal is in the gap.
    width: 130, narrow: 118, height: 130, gap: 8, padX: 16, padY: 8, font: 30, variants: 5, order: 'reading', round: true, wideCard: true,
    region: area => ({ x: area.x + 18, y: area.y + 9, width: area.width - 36, height: area.height - 22, top: 0, bottom: 0 }),
};
