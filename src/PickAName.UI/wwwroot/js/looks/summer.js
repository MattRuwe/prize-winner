// Summer's shape on the name board: beach balls, with the name on the plain disc in the middle (nameboard.js, CAP-07).
window.nameboard.shapes['summer'] = {
    // padX is the striped rim, an em each side in summer.css.
    width: 130, narrow: 118, height: 130, gap: 3, padX: 20, padY: 8, font: 30, variants: 5, order: 'reading', round: true, wideCard: true,
    region: area => ({ x: area.x + 14, y: area.y + 5, width: area.width - 28, height: area.height - 15, top: 0, bottom: 0 }),
};
