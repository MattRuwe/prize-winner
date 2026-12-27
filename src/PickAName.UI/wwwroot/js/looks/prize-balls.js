// Prize balls' shape on the name board: balls piled in a glass dome (nameboard.js, CAP-07).
(function () {
    function domeOf(area) {
        const width = Math.max(0, area.width - 28);
        const height = Math.max(0, area.height - 10 - Math.min(48, area.height * 0.09));
        return {
            x: area.x + 14, y: area.y + 10, width: width, height: height,
            top: Math.min(230, width * 0.3, height * 0.36), bottom: Math.min(110, width * 0.2, height * 0.2),
        };
    }

    window.nameboard.shapes['prize-balls'] = {
        width: 128, narrow: 110, height: 128, gap: 1, padX: 8, padY: 8, font: 28, variants: 5, order: 'pile', round: true,
        region: function (area) {
            const dome = domeOf(area);
            const glass = 10;
            return {
                x: dome.x + glass, y: dome.y + glass, width: dome.width - 2 * glass, height: dome.height - 2 * glass,
                top: Math.max(0, dome.top - glass), bottom: Math.max(0, dome.bottom - glass),
            };
        },
        scene: function (area) {
            const dome = domeOf(area);
            return { '--dome-top': dome.top, '--dome-bottom': dome.bottom, '--dome-height': dome.height };
        },
    };
})();
