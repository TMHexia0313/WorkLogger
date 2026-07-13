// ===== 時刻フォーマット =====
// "yyyy/MM/dd H:mm:ss JST" (PC側 ImportParser 互換)
function fmt(d) {
  var p = n => (n < 10 ? "0" : "") + n;
  return d.getFullYear() + "/" + p(d.getMonth()+1) + "/" + p(d.getDate())
    + " " + d.getHours() + ":" + p(d.getMinutes()) + ":" + p(d.getSeconds()) + " JST";
}

// 開始時刻文字列 → "MM/dd(曜)"
function dateLabel(startStr) {
  var m = startStr.match(/^(\d+)\/(\d+)\/(\d+)/);
  if (!m) return "";
  var d = new Date(+m[1], +m[2]-1, +m[3]);
  var w = ["日","月","火","水","木","金","土"][d.getDay()];
  var p = n => (n < 10 ? "0" : "") + n;
  return p(+m[2]) + "/" + p(+m[3]) + "(" + w + ")";
}

// 時刻部分 "H:mm" 抽出
function timeLabel(s) {
  var m = s.match(/ (\d+:\d+)/);
  return m ? m[1] : s;
}

// ===== localStorage アクセス =====
function gc() { return JSON.parse(localStorage.getItem("wl_current") || "null"); }
function gl() { return JSON.parse(localStorage.getItem("wl_log") || "[]"); }
function sl(l) { localStorage.setItem("wl_log", JSON.stringify(l)); }

function escapeHtml(s) {
  s = String(s == null ? "" : s);  // undefined/null を空文字に
  return s.replace(/&/g,"&amp;").replace(/</g,"&lt;").replace(/>/g,"&gt;");
}

// ===== 再描画 =====
function rn() {
  var c = gc(), st = document.getElementById("st");
  if (c) { st.className = "work"; st.textContent = "作業中: " + c.desc; }
  else { st.className = "idle"; st.textContent = "待機中"; }

  var l = gl(), u = document.getElementById("lg");
  u.innerHTML = "";
  if (l.length === 0) {
    u.innerHTML = '<div class="empty">まだ記録がありません</div>';
    return;
  }
  // 新しい順に表示
  l.slice().reverse().forEach(function(r, ri) {
    var realIdx = l.length - 1 - ri;
    var li = document.createElement("li");
    var info = document.createElement("div");
    info.className = "info";
    info.innerHTML = '<div class="date">' + dateLabel(r.start) + '</div>'
      + '<div class="time">' + timeLabel(r.start) + " 〜 " + timeLabel(r.end) + '</div>'
      + '<div class="desc">' + escapeHtml(r.desc) + '</div>';
    var del = document.createElement("button");
    del.className = "del";
    del.textContent = "×";
    del.onclick = function() { delRec(realIdx); };
    li.appendChild(info);
    li.appendChild(del);
    u.appendChild(li);
  });
}

// ===== 作業開始 (状態機械: 二重開始防止 + カンマチェック) =====
function ss() {
  if (gc()) { alert("既に作業中です"); return; }
  var d = prompt("作業内容を入力");
  if (!d) return;
  if (d.indexOf(",") >= 0) { alert("作業内容にカンマ(,)は使えません"); return; }
  localStorage.setItem("wl_current", JSON.stringify({ desc: d, start: fmt(new Date()) }));
  rn();
}

// ===== 作業終了 (状態機械: 未開始防止) =====
function ee() {
  var c = gc();
  if (!c) { alert("作業していません"); return; }
  var l = gl();
  l.push({ desc: c.desc, start: c.start, end: fmt(new Date()) });
  sl(l);
  localStorage.removeItem("wl_current");
  rn();
}

// ===== 個別削除 =====
function delRec(i) {
  if (!confirm("この記録を削除しますか?")) return;
  var l = gl();
  l.splice(i, 1);
  sl(l);
  rn();
}

// ===== Teams用コピー =====
function cp() {
  var l = gl();
  if (l.length === 0) { alert("記録がありません"); return; }
  var t = l.map(r => r.desc + "," + r.start + "," + r.end).join("\n");
  if (navigator.clipboard && navigator.clipboard.writeText) {
    navigator.clipboard.writeText(t)
      .then(() => alert("コピーしました"))
      .catch(() => prompt("コピーしてください", t));
  } else {
    prompt("コピーしてください", t);
  }
}

// ===== 全クリア =====
function cl() {
  if (!confirm("記録を全て消しますか?")) return;
  localStorage.removeItem("wl_log");
  rn();
}

// 初期描画
rn();