const film = document.getElementById('film');
const vertical = window.matchMedia('(max-aspect-ratio: 4/5)').matches;
film.poster = vertical ? 'film-portrait.png' : 'film.png';
film.volume = 0.55;
window.addEventListener('pagehide', () => film.pause());
