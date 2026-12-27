// Winter's shape on the name board: snowballs in knit hats, with a snowman beside them (nameboard.js, CAP-07).
(function () {
    // How wide the snowman is: none on a board too small to give up the room.
    const snowman = area => area.width < 700 || area.height < 500 ? 0 : Math.round(Math.min(area.width * 0.18, area.height * 0.3));

    window.nameboard.shapes['winter'] = {
        // padX is the shaded rim, and the brim of the hat. rise is the part of the hat above the ball.
        width: 122, narrow: 114, height: 122, rise: 9, gap: 3, padX: 14, padY: 8, font: 29, variants: 5, order: 'reading', round: true, wideCard: true,
        region: area => ({ x: area.x + 12, y: area.y + 11, width: area.width - 22 - snowman(area), height: area.height - 21, top: 0, bottom: 0 }),
        scene: area => ({ '--snowman': snowman(area) }),
    };
})();
