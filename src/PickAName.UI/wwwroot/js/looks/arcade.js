// Arcade's shape on the name board: the rows of a high-score table (nameboard.js, CAP-07).
window.nameboard.shapes['arcade'] = {
    // padX holds the row's pixel icon too, which arcade.css puts to the left of the name.
    width: 236, narrow: 184, height: 50, gap: 13, padX: 46, padY: 5, font: 32, variants: 5, order: 'reading', blanks: true,
    // Inside the frame, under its title.
    region: area => ({ x: area.x + 30, y: area.y + 66, width: area.width - 60, height: area.height - 94, top: 0, bottom: 0 }),
};
