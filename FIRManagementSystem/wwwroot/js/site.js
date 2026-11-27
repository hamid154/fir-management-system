// FIR Management System — small JS: print button + delete confirm + count-up
document.addEventListener('DOMContentLoaded', function () {
    // Notification bell: unread count badge + latest notifications.
    var badge = document.getElementById('notifBadge');
    if (badge) {
        fetch('/Notifications/UnreadCount')
            .then(function (r) { return r.json(); })
            .then(function (d) {
                if (d.count > 0) {
                    badge.textContent = d.count > 99 ? '99+' : d.count;
                    badge.style.display = '';
                }
            })
            .catch(function () { /* bell stays hidden without JS/network */ });
        var bell = document.getElementById('notifBell');
        if (bell) {
            bell.addEventListener('show.bs.dropdown', function () {
                var list = document.getElementById('notifList');
                fetch('/Notifications/Latest')
                    .then(function (r) { return r.json(); })
                    .then(function (items) {
                        if (!list) return;
                        if (!items || items.length === 0) {
                            list.innerHTML = '<span class="dropdown-item-text text-muted">No notifications yet.</span>';
                            return;
                        }
                        list.innerHTML = items.map(function (n) {
                            var link = n.link ? '<a href="' + n.link + '" class="small">View</a>' : '';
                            return '<div class="dropdown-item-text' + (n.isRead ? ' text-muted' : ' fw-bold') + '">'
                                + '<div>' + n.title + '</div>'
                                + '<div class="small">' + n.message + '</div>'
                                + '<div class="small text-muted">' + n.createdAt + ' ' + link + '</div></div>';
                        }).join('');
                    })
                    .catch(function () { /* keep the loading text */ });
            });
        }
    }

    // Print buttons (Print view + Details view)
    document.querySelectorAll('[data-print]').forEach(function (btn) {
        btn.addEventListener('click', function () { window.print(); });
    });

    // Delete confirm (Admin -> Stations)
    document.querySelectorAll('[data-confirm]').forEach(function (el) {
        el.addEventListener('submit', function (e) {
            if (!confirm(el.getAttribute('data-confirm'))) e.preventDefault();
        });
    });

    // Animated count-up for dashboard / admin stat numbers.
    // Elements carry data-count="N" and already show N server-side,
    // so the page is correct even without JS.
    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    document.querySelectorAll('[data-count]').forEach(function (el) {
        var target = parseInt(el.getAttribute('data-count'), 10);
        if (isNaN(target)) return;
        if (reduceMotion) { el.textContent = target; return; }
        var duration = 900;
        var start = null;
        el.textContent = '0';
        function tick(now) {
            if (start === null) start = now;
            var p = Math.min((now - start) / duration, 1);
            var eased = 1 - Math.pow(1 - p, 3);
            el.textContent = Math.round(target * eased);
            if (p < 1) requestAnimationFrame(tick);
        }
        requestAnimationFrame(tick);
    });

    // Animate status-breakdown bars to their target width on load.
    // The width is already set inline server-side, so without JS the
    // bars are still correct — JS just replays the fill animation.
    document.querySelectorAll('.stat-bar .fill[data-w]').forEach(function (bar) {
        var w = bar.getAttribute('data-w');
        bar.style.width = '0%';
        requestAnimationFrame(function () {
            requestAnimationFrame(function () { bar.style.width = w + '%'; });
        });
    });
});
