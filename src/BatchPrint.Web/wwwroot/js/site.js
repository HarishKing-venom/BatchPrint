// Batch Print: refreshes the status panel, asks before reprints and other risky commands.
(() => {
  let holdRefresh = false;   // true while a reprint is being confirmed, so its form isn't replaced

  const panel = document.getElementById('status-panel');
  if (panel) {
    const url = panel.dataset.url;
    const everyMs = Number(panel.dataset.refreshMs) || 1000;
    let timer;
    let refreshing = false;

    const setTitle = () => {
      const title = panel.firstElementChild?.dataset.title;
      if (title) document.title = title;
    };

    const schedule = () => {
      clearTimeout(timer);
      if (!document.hidden) timer = setTimeout(refresh, everyMs);
    };

    async function refresh() {
      if (refreshing) return;
      refreshing = true;
      try {
        const response = await fetch(url, { cache: 'no-store' });
        const html = response.ok ? await response.text() : null;
        if (html && !holdRefresh) {
          panel.innerHTML = html;
          if (panel.firstElementChild?.dataset.open === 'false') {
            location.href = '/';   // the run is no longer open: back to the start screen
            return;
          }
          setTitle();
        }
      } catch {
        // Network blip: try again on the next tick.
      } finally {
        refreshing = false;
      }
      schedule();
    }

    // Stop refreshing while the tab is hidden; refresh at once when it's shown again.
    document.addEventListener('visibilitychange', () => (document.hidden ? clearTimeout(timer) : refresh()));
    setTitle();
    schedule();
  }

  document.addEventListener('submit', async (event) => {
    const form = event.target;

    if (form.dataset.confirm && !confirm(form.dataset.confirm)) {
      event.preventDefault();
      return;
    }

    if ('reprint' in form.dataset) {
      event.preventDefault();
      holdRefresh = true;
      let submitted = false;
      try {
        const query = new URLSearchParams(new FormData(form));
        query.delete('__RequestVerificationToken');
        const response = await fetch(`${form.action.replace(/\/reprint$/, '/reprint-count')}?${query}`);
        const { count, alreadyCompleted } = await response.json();
        if (count === 0) {
          alert('Nothing to reprint. Labels being sent or waiting to be sent are skipped.');
        } else if (confirm(`Reprint ${count.toLocaleString()} label(s)? ${alreadyCompleted.toLocaleString()} already completed.`)) {
          form.submit();
          submitted = true;
        }
      } finally {
        if (!submitted) holdRefresh = false;
      }
      return;
    }

    const busy = form.querySelector('[data-busy]');
    if (busy) {
      busy.disabled = true;
      busy.textContent = busy.dataset.busy;
    }
  });
})();
