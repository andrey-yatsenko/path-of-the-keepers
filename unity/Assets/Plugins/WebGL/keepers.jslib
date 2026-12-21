// Окно браузера с текстом и кнопкой «Скопировать»: Safari разрешает буфер обмена только по нажатию на саму страницу.
mergeInto(LibraryManager.library, {
  KeepersShowText: function (titlePtr, textPtr, copyPtr, donePtr, closePtr) {
    var s = [titlePtr, textPtr, copyPtr, donePtr, closePtr].map(function (p) { return UTF8ToString(p); });
    var box = document.createElement('div');
    box.style.cssText = 'position:fixed;inset:0;z-index:50;background:#0a140fee;color:#f2ebd6;font:16px sans-serif;display:flex;flex-direction:column;gap:12px;padding:24px;box-sizing:border-box';
    var h = document.createElement('b'); h.textContent = s[0];
    var t = document.createElement('textarea'); t.value = s[1]; t.readOnly = true;
    t.style.cssText = 'flex:1;background:#14261c;color:inherit;border:1px solid #3d5c4a;border-radius:10px;padding:10px;font:13px monospace';
    function btn(label, bg, fn) { var b = document.createElement('button'); b.textContent = label; b.style.cssText = 'padding:14px;border:0;border-radius:10px;font:bold 16px sans-serif;color:#fff;background:' + bg; b.onclick = fn; return b; }
    var copy = btn(s[2], '#3d8045', function () {
      function old() { t.focus(); t.select(); if (document.execCommand('copy')) copy.textContent = s[3]; }
      if (navigator.clipboard) navigator.clipboard.writeText(s[1]).then(function () { copy.textContent = s[3]; }, old); else old();
    });
    box.append(h, t, copy, btn(s[4], '#8a6a25', function () { box.remove(); }));
    document.body.appendChild(box);
  }
});
