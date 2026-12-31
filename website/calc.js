// The premium calculator. Everything stays in the page.
(() => {
  const $ = id => document.getElementById(id);
  const read = el => {
    const latin = el.value.replace(/[۰-۹]/g, c => c.charCodeAt(0) - 1776).replace(/[٠-٩]/g, c => c.charCodeAt(0) - 1632);
    return Math.min(Number(latin.replace(/\D/g, '')) || 0, 1e12);
  };
  const show = n => Math.round(n).toLocaleString('fa-IR');
  function update() {
    const days = Math.min(read($('days')), 31);
    const base = read($('wage')) * days + read($('extra'));
    const parts = { worker: Math.round(base * 0.07), employer: Math.round(base * 0.2), unemployment: Math.round(base * 0.03) };
    for (const k in parts) $('o-' + k).textContent = show(parts[k]);
    $('o-total').textContent = show(parts.worker + parts.employer + parts.unemployment);
  }
  $('calc').addEventListener('input', update);
  $('calc').addEventListener('submit', e => e.preventDefault());
  $('calc').addEventListener('focusout', e => { if (e.target.value.trim()) e.target.value = show(e.target.id === 'days' ? Math.min(read(e.target), 31) : read(e.target)); update(); });
  update();
})();
