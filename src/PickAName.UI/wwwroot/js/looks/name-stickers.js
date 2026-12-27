// Name stickers' shape on the name board: "Hello my name is" stickers (nameboard.js, CAP-07).
window.nameboard.shapes['name-stickers'] = {
    width: 156, narrow: 146, height: 116, band: 28, gap: 11, padX: 12, padY: 4, font: 33, variants: 4, order: 'center', tilt: 4,
    adorn: function (item, make) {
        const band = make('nb-band', item);
        const hello = document.createElement('b');
        hello.textContent = 'Hello';
        band.append(hello, ' my name is');
    },
};
