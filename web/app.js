/*
 * Prism Pets — Zero-Injection Standalone Windows Desktop Pets
 * Copyright (C) 2026 Ming12727 (https://github.com/Ming12727)
 * SPDX-License-Identifier: GPL-3.0-only
 * Derived from RMvdesi/obsidian-prism (https://github.com/RMvdesi/obsidian-prism).
 */
(function () {
  'use strict';

  var stageEl = document.getElementById('mascot-stage');
  var menuEl = document.getElementById('pet-ctx-menu');
  var moveBarEl = document.getElementById('move-bar');
  var moveGripEl = document.getElementById('move-grip');
  var moveCoordsEl = document.getElementById('move-coords');
  var moveGuideEl = document.getElementById('move-guide');
  var moveDoneBtn = document.getElementById('move-done-btn');
  var signEl = document.getElementById('pet-signboard');
  var signTextEl = document.getElementById('pet-sign-text');
  var pillEl = document.getElementById('pet-pill');
  var pillTextEl = document.getElementById('pet-pill-text');
  var pillActionsEl = document.getElementById('pet-pill-actions');
  var rig = null;
  var currentCfg = {
    mascot: 'crab',
    camp: 'gemini',
    winter: false,
    habitat: 'auto',
    theme: 'dark',
    autoDoze: true,
    clickSound: true,
    streaming: false,
    clickThroughLocked: false,
    keyboardSync: false,
    slashAutoRotate: true,
    windowPerch: false,
    autoHideFullscreen: true,
    batteryMood: true,
    musicSync: false,
    breakReminderMinutes: 0,
    focusSign: '',
    focusSignPinned: false,
  };
  var pillHideTimer = 0;
  var pillMode = ''; // '' | 'breakPrompt' | 'resting' | 'power' | 'info'
  var restTimer = 0;
  var restRemainingSec = 0;
  var signHideTimer = 0;
  var signCycleTimer = 0;
  var lastSignText = '';
  var lastSignPinned = false;
  var pendingBridgeCalls = {};
  var bridgeSeq = 0;
  var lastHitSig = '';
  var modalOpen = false;
  var lastModalState = false;
  var moveMode = false;
  var isDraggingNow = false;
  var petPointer = null;
  var lastPetReleaseAt = 0;
  var audioCtx = null;
  var PET_PITCH = { clawd: 1.0, cat: 1.06, whale: 0.88, dragon: 0.95, mini: 1.2 };

  function ensureAudioCtx() {
    if (currentCfg.clickSound === false) return null;
    try {
      var AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) return null;
      if (!audioCtx) audioCtx = new AC();
      if (audioCtx.state === 'suspended' && typeof audioCtx.resume === 'function') {
        audioCtx.resume().catch(function () {});
      }
      return audioCtx;
    } catch (e) {
      return null;
    }
  }

  function playTone(ctx, startAt, freq, endFreq, dur, peakGain, type) {
    var osc = ctx.createOscillator();
    var gain = ctx.createGain();
    osc.type = type || 'sine';
    osc.frequency.setValueAtTime(freq, startAt);
    if (endFreq && endFreq !== freq) {
      osc.frequency.exponentialRampToValueAtTime(Math.max(40, endFreq), startAt + dur);
    }
    gain.gain.setValueAtTime(0.0001, startAt);
    gain.gain.linearRampToValueAtTime(peakGain, startAt + 0.007);
    gain.gain.exponentialRampToValueAtTime(0.0001, startAt + dur);
    osc.connect(gain);
    gain.connect(ctx.destination);
    osc.start(startAt);
    osc.stop(startAt + dur + 0.02);
  }

  function playFilteredTone(ctx, startAt, freq, endFreq, dur, peakGain, type, cutoffHz) {
    var osc = ctx.createOscillator();
    var filter = ctx.createBiquadFilter();
    var gain = ctx.createGain();
    osc.type = type || 'sawtooth';
    osc.frequency.setValueAtTime(freq, startAt);
    if (endFreq && endFreq !== freq) {
      osc.frequency.exponentialRampToValueAtTime(Math.max(40, endFreq), startAt + dur);
    }
    filter.type = 'lowpass';
    filter.frequency.setValueAtTime(cutoffHz || 900, startAt);
    gain.gain.setValueAtTime(0.0001, startAt);
    gain.gain.linearRampToValueAtTime(peakGain, startAt + 0.008);
    gain.gain.exponentialRampToValueAtTime(0.0001, startAt + dur);
    osc.connect(filter);
    filter.connect(gain);
    gain.connect(ctx.destination);
    osc.start(startAt);
    osc.stop(startAt + dur + 0.02);
  }

  function countTowerMembers() {
    try {
      var snap = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
      if (!snap || !Array.isArray(snap.towers)) return 0;
      var total = 0;
      for (var i = 0; i < snap.towers.length; i++) {
        var tw = snap.towers[i];
        if (Array.isArray(tw)) total += tw.length;
        else if (tw && Array.isArray(tw.members)) total += tw.members.length;
        else if (tw && Array.isArray(tw.ids)) total += tw.ids.length;
        else if (tw && typeof tw.size === 'number') total += tw.size;
        else total += 2;
      }
      return total;
    } catch (e) {
      return 0;
    }
  }

  function playPetSound(kind, detail) {
    if (currentCfg.clickSound === false) return;
    var ctx = ensureAudioCtx();
    if (!ctx) return;
    try {
      var now = ctx.currentTime;
      var p = PET_PITCH[detail] || 1.0;
      if (kind === 'spark') {
        // 第1下：冒星星 — 清亮上扬仙女闪烁双音
        playTone(ctx, now, 1046.5 * p, 1046.5 * p, 0.18, 0.095, 'sine');
        playTone(ctx, now, 2093.0 * p, 2093.0 * p, 0.09, 0.028, 'triangle');
        playTone(ctx, now + 0.052, 1567.98 * p, 1567.98 * p, 0.26, 0.105, 'sine');
        playTone(ctx, now + 0.052, 3135.96 * p, 3135.96 * p, 0.12, 0.03, 'triangle');
      } else if (kind === 'note') {
        // 第2下：冒音符 — 轻快三连音小旋律 (E5-G5-C6)
        var phrase = [659.25, 783.99, 1046.5];
        var durs = [0.20, 0.20, 0.30];
        for (var i = 0; i < phrase.length; i++) {
          var t0 = now + i * 0.072;
          var f0 = phrase[i] * p;
          playTone(ctx, t0, f0, f0, durs[i], 0.10, 'sine');
          playTone(ctx, t0, f0 * 2, f0 * 2, durs[i] * 0.65, 0.026, 'triangle');
        }
      } else if (kind === 'question') {
        // 第3下：冒问号 — 俏皮上扬滑音“嗯？”
        playTone(ctx, now, 520 * p, 880 * p, 0.16, 0.105, 'sine');
        playTone(ctx, now + 0.125, 880 * p, 932 * p, 0.14, 0.055, 'triangle');
      } else if (kind === 'exclaim') {
        // 第4下：冒感叹号 — 利落惊跳提示音“！”
        playTone(ctx, now, 783.99 * p, 1174.66 * p, 0.065, 0.105, 'triangle');
        playTone(ctx, now + 0.042, 1174.66 * p, 1174.66 * p, 0.22, 0.12, 'sine');
        playTone(ctx, now + 0.042, 587.33 * p, 587.33 * p, 0.15, 0.05, 'triangle');
      } else if (kind === 'angry') {
        // 第5下：生气 — 柔和低通双声小闷哼“哼哼！”
        playFilteredTone(ctx, now, 330 * p, 246 * p, 0.105, 0.095, 'sawtooth', 900);
        playFilteredTone(ctx, now + 0.115, 294 * p, 196 * p, 0.15, 0.105, 'sawtooth', 900);
      } else if (kind === 'stack') {
        var depth = Math.max(2, Math.min(6, Number(detail) || 2));
        var root = 523.25 * Math.pow(1.12246, depth - 2);
        playTone(ctx, now, root * 0.72, root, 0.09, 0.08, 'sine');
        playTone(ctx, now + 0.015, root, root, 0.26, 0.11, 'sine');
        playTone(ctx, now + 0.085, root * 1.25, root * 1.25, 0.30, 0.10, 'triangle');
      } else if (kind === 'drop') {
        playTone(ctx, now, 340, 210, 0.09, 0.065, 'sine');
      }
    } catch (e) {}
  }

  window.__prismPetsOnSoundEvent = function (kind, petKind) {
    playPetSound(kind, petKind);
  };
  var readySent = false;
  var hitTimer = 0;
  var modalObserver = null;

  var ROSTER_CYCLE = ['crab', 'minis', 'quad', 'quad-minis'];
  var ROSTER_LABEL = {
    crab: '双宠',
    minis: '双宠+蟹',
    quad: '四宠',
    'quad-minis': '四宠+蟹',
  };

  function hasNativeHost() {
    return !!(
      (window.chrome && window.chrome.webview && typeof window.chrome.webview.postMessage === 'function') ||
      (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.prismPets && typeof window.webkit.messageHandlers.prismPets.postMessage === 'function')
    );
  }

  function postHost(msg) {
    try {
      if (window.chrome && window.chrome.webview && typeof window.chrome.webview.postMessage === 'function') {
        window.chrome.webview.postMessage(msg);
      } else if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.prismPets && typeof window.webkit.messageHandlers.prismPets.postMessage === 'function') {
        window.webkit.messageHandlers.prismPets.postMessage(msg);
      }
    } catch (e) {}
  }

  // Bridge for mascot-bond-core.js disk persistence (data/bond.json)
  window.__agPrismDockBridge = {
    call: function (action, payload) {
      return new Promise(function (resolve) {
        if (!hasNativeHost()) {
          resolve({ ok: false });
          return;
        }
        var id = 'b' + (++bridgeSeq);
        var timer = setTimeout(function () {
          if (pendingBridgeCalls[id]) {
            delete pendingBridgeCalls[id];
            resolve({ ok: false, timeout: true });
          }
        }, 4000);
        pendingBridgeCalls[id] = function (res) {
          clearTimeout(timer);
          resolve(res || { ok: false });
        };
        postHost({
          type: 'bridge',
          id: id,
          action: action,
          payload: payload || {},
        });
      });
    },
  };

  function applyThemeAttr(theme) {
    var val = theme === 'light' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-ag-cs-theme', val);
  }

  function applyConfig(patch, notifyHost) {
    if (patch && typeof patch === 'object') {
      for (var k in patch) {
        if (Object.prototype.hasOwnProperty.call(patch, k)) {
          currentCfg[k] = patch[k];
        }
      }
    }
    applyThemeAttr(currentCfg.theme);
    if (rig) {
      rig.setState({
        mascot: currentCfg.mascot,
        camp: currentCfg.camp,
        winter: !!currentCfg.winter,
        streaming: !!currentCfg.streaming,
        autoDoze: currentCfg.autoDoze !== false,
        slashAutoRotate: currentCfg.slashAutoRotate !== false,
        alwaysActive: true,
        reducedMotion: false,
      });
      if (typeof rig.setHabitatPreview === 'function') {
        rig.setHabitatPreview(currentCfg.habitat || 'auto');
      }
    }
    if (notifyHost) {
      postHost({ type: 'configPatch', patch: patch });
    }
    syncFocusSign();
    reportHitboxes(true);
  }

  function positionOverlayAboveLeader(el, bottomOffsetPx) {
    if (!el || el.hidden) return;
    var vw = Math.max(120, window.innerWidth || 720);
    var centerX = vw * 0.5;
    try {
      var snap = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
      if (snap && Array.isArray(snap.actors) && snap.actors.length) {
        var r = snap.actors[0].rect;
        if (r && r.right > r.left) {
          centerX = (r.left + r.right) * 0.5;
        }
      }
    } catch (e) {}
    var w = el.offsetWidth || 120;
    var left = Math.round(Math.max(10, Math.min(vw - w - 10, centerX - w * 0.5)));
    var prevLeft = parseFloat(el.style.left);
    if (isNaN(prevLeft) || Math.abs(prevLeft - left) >= 2) {
      el.style.left = left + 'px';
    }
    var targetBottom = bottomOffsetPx + 'px';
    if (el.style.bottom !== targetBottom) {
      el.style.bottom = targetBottom;
    }
  }

  function updateOverlayPositions() {
    var signVisible = !!(signEl && !signEl.hidden);
    if (signVisible) {
      positionOverlayAboveLeader(signEl, 88);
    }
    if (pillEl && !pillEl.hidden) {
      positionOverlayAboveLeader(pillEl, signVisible ? 122 : 88);
    }
  }

  function clearSignTimers() {
    if (signHideTimer) { clearTimeout(signHideTimer); signHideTimer = 0; }
    if (signCycleTimer) { clearInterval(signCycleTimer); signCycleTimer = 0; }
  }

  function showSignTemporarily(ms) {
    if (!signEl || !currentCfg.focusSign) return;
    if (signTextEl) signTextEl.textContent = currentCfg.focusSign;
    signEl.hidden = false;
    updateOverlayPositions();
    reportHitboxes(true);
    if (signHideTimer) clearTimeout(signHideTimer);
    if (!currentCfg.focusSignPinned) {
      signHideTimer = setTimeout(function () {
        signHideTimer = 0;
        if (signEl && !currentCfg.focusSignPinned) {
          signEl.hidden = true;
          updateOverlayPositions();
          reportHitboxes(true);
        }
      }, ms || 8000);
    }
  }

  function syncFocusSign() {
    var text = typeof currentCfg.focusSign === 'string' ? currentCfg.focusSign.trim() : '';
    var pinned = !!currentCfg.focusSignPinned;
    if (!text) {
      clearSignTimers();
      lastSignText = '';
      lastSignPinned = false;
      if (signEl && !signEl.hidden) {
        signEl.hidden = true;
        updateOverlayPositions();
      }
      return;
    }
    var changed = (text !== lastSignText) || (pinned !== lastSignPinned);
    lastSignText = text;
    lastSignPinned = pinned;
    if (signTextEl) signTextEl.textContent = text;
    if (pinned) {
      clearSignTimers();
      if (signEl) signEl.hidden = false;
      updateOverlayPositions();
      return;
    }
    if (changed) {
      clearSignTimers();
      showSignTemporarily(8000);
      signCycleTimer = setInterval(function () {
        if (!currentCfg.focusSign || currentCfg.focusSignPinned) return;
        if (moveMode || modalOpen) return;
        var snap = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
        if (snap && snap.dozing) return;
        showSignTemporarily(8000);
      }, 120000);
    }
  }

  function clearPillTimers() {
    if (pillHideTimer) { clearTimeout(pillHideTimer); pillHideTimer = 0; }
    if (restTimer) { clearInterval(restTimer); restTimer = 0; }
  }

  function hidePetPill() {
    clearPillTimers();
    pillMode = '';
    restRemainingSec = 0;
    if (pillEl && !pillEl.hidden) {
      pillEl.hidden = true;
      if (pillActionsEl) pillActionsEl.textContent = '';
      reportHitboxes(true);
    }
  }

  function showPetPill(mode, text, buttons, autoHideMs) {
    if (!pillEl || !pillTextEl || !pillActionsEl) return;
    clearPillTimers();
    pillMode = mode || 'info';
    pillTextEl.textContent = text || '';
    pillActionsEl.textContent = '';
    if (Array.isArray(buttons)) {
      for (var i = 0; i < buttons.length; i++) {
        (function (spec) {
          var b = document.createElement('button');
          b.type = 'button';
          b.textContent = spec.label;
          if (spec.primary) b.className = 'is-primary';
          b.addEventListener('click', function (ev) {
            ev.stopPropagation();
            if (typeof spec.onClick === 'function') spec.onClick();
          });
          pillActionsEl.appendChild(b);
        })(buttons[i]);
      }
    }
    pillEl.hidden = false;
    updateOverlayPositions();
    reportHitboxes(true);
    if (autoHideMs && autoHideMs > 0) {
      pillHideTimer = setTimeout(function () {
        pillHideTimer = 0;
        hidePetPill();
      }, autoHideMs);
    }
  }

  function formatMmSs(sec) {
    var s = Math.max(0, Math.round(sec));
    var mm = Math.floor(s / 60);
    var ss = s % 60;
    return (mm < 10 ? '0' : '') + mm + ':' + (ss < 10 ? '0' : '') + ss;
  }

  function startRestCountdown() {
    restRemainingSec = 300;
    postHost({ type: 'breakAck', startRest: true });
    showPetPill('resting', '休息中 ' + formatMmSs(restRemainingSec), [
      {
        label: '跳过',
        primary: false,
        onClick: function () { hidePetPill(); },
      },
    ], 0);
    restTimer = setInterval(function () {
      restRemainingSec -= 1;
      if (restRemainingSec <= 0) {
        clearPillTimers();
        if (rig && typeof rig.triggerBreakCue === 'function') {
          rig.triggerBreakCue('restDone');
        }
        showPetPill('info', '休息结束 · 继续加油', [], 4000);
        return;
      }
      if (pillTextEl) {
        pillTextEl.textContent = '休息中 ' + formatMmSs(restRemainingSec);
      }
    }, 1000);
  }

  function getActiveTargetPetId() {
    if (!rig) return 'cat';
    var snap = rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
    if (snap && Array.isArray(snap.actors) && snap.actors.length) {
      if (snap.actors.some(function (a) { return a.id === 'cat'; })) return 'cat';
      return snap.actors[0].id;
    }
    return 'cat';
  }

  function runDemo(cmd) {
    if (!rig || !cmd) return;
    if (cmd === 'feedDonut') {
      rig.feed(getActiveTargetPetId(), 'donut');
    } else if (cmd === 'feedCoffee') {
      rig.feed(getActiveTargetPetId(), 'coffee');
    } else {
      rig.triggerDemo(cmd);
    }
    reportHitboxes(true);
  }

  function checkModalState() {
    var found = !!document.querySelector('[data-ag-mascot-codex-modal="1"]');
    modalOpen = found;
    if (found !== lastModalState) {
      lastModalState = found;
      postHost({ type: 'modal', open: found });
      reportHitboxes(true);
    }
    return found;
  }

  function openCodex() {
    closeCtxMenu();
    var ui = window.__agPrismMascotCodexUi;
    if (!ui || typeof ui.openCodex !== 'function') return;
    try {
      ui.openCodex({
        doc: document,
        win: window,
        getLang: function () { return 'zh-CN'; },
      });
    } catch (e) {}
    checkModalState();
    setTimeout(checkModalState, 50);
  }

  function closeCtxMenu() {
    if (!menuEl) return;
    if (!menuEl.hidden) {
      menuEl.hidden = true;
      menuEl.textContent = '';
      reportHitboxes(true);
    }
  }

  function addMenuBtn(label, hint, onClick) {
    var btn = document.createElement('button');
    btn.type = 'button';
    var left = document.createElement('span');
    left.textContent = label;
    btn.appendChild(left);
    if (hint) {
      var right = document.createElement('span');
      right.textContent = hint;
      right.style.opacity = '0.58';
      right.style.fontSize = '11px';
      btn.appendChild(right);
    }
    btn.addEventListener('click', function (ev) {
      ev.stopPropagation();
      closeCtxMenu();
      onClick();
    });
    menuEl.appendChild(btn);
  }

  function openCtxMenu(clientX, clientY) {
    if (hasNativeHost()) {
      closeCtxMenu();
      var snap0 = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
      var hasTower0 = !!(snap0 && Array.isArray(snap0.towers) && snap0.towers.length > 0);
      postHost({ type: 'openQuickMenu', hasTower: hasTower0 });
      return;
    }
    if (!menuEl) return;
    menuEl.textContent = '';

    addMenuBtn('喂甜甜圈', '右键', function () { runDemo('feedDonut'); });
    addMenuBtn('喂咖啡', '', function () { runDemo('feedCoffee'); });
    addMenuBtn('随机剧场', '', function () { runDemo('theater'); });
    addMenuBtn('荧光棒', '', function () { runDemo('cheerSticks'); });
    addMenuBtn('叠叠乐 / 散开', '', function () {
      var snap = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
      var hasTower = snap && Array.isArray(snap.towers) && snap.towers.length > 0;
      runDemo(hasTower ? 'unstack' : 'stack');
    });

    menuEl.appendChild(document.createElement('hr'));

    var curIdx = ROSTER_CYCLE.indexOf(currentCfg.mascot);
    var nextRoster = ROSTER_CYCLE[(curIdx + 1) % ROSTER_CYCLE.length];
    addMenuBtn('切换阵容', ROSTER_LABEL[nextRoster] || nextRoster, function () {
      applyConfig({ mascot: nextRoster }, true);
    });
    addMenuBtn('冬日围巾帽', currentCfg.winter ? '开' : '关', function () {
      applyConfig({ winter: !currentCfg.winter }, true);
    });
    addMenuBtn('一直敲键盘', currentCfg.streaming ? '开' : '关', function () {
      applyConfig({ streaming: !currentCfg.streaming }, true);
    });
    addMenuBtn('跟随打字', currentCfg.keyboardSync ? '开' : '关', function () {
      applyConfig({ keyboardSync: !currentCfg.keyboardSync }, true);
    });
    addMenuBtn('窗口栖息', currentCfg.windowPerch ? '开' : '关', function () {
      applyConfig({ windowPerch: !currentCfg.windowPerch }, true);
    });
    addMenuBtn('音乐节拍', currentCfg.musicSync ? '开' : '关', function () {
      applyConfig({ musicSync: !currentCfg.musicSync }, true);
    });
    addMenuBtn('点击音效', currentCfg.clickSound !== false ? '开' : '关', function () {
      var next = !(currentCfg.clickSound !== false);
      applyConfig({ clickSound: next }, true);
      if (next) playPetSound('spark', 'clawd');
    });
    addMenuBtn('彩虹猫', '', function () { runDemo('chromaCat'); });

    menuEl.appendChild(document.createElement('hr'));

    addMenuBtn('羁绊图鉴', '', openCodex);
    addMenuBtn('调整位置', '', function () {
      postHost({ type: 'setMoveMode', enabled: true });
    });
    addMenuBtn('锁定穿透', currentCfg.clickThroughLocked ? '开' : '关', function () {
      applyConfig({ clickThroughLocked: !currentCfg.clickThroughLocked }, true);
    });

    menuEl.hidden = false;
    var vw = window.innerWidth || 800;
    var vh = window.innerHeight || 340;
    var mw = 180;
    var mh = Math.min(vh - 12, menuEl.offsetHeight || 280);
    var left = Math.max(8, Math.min(vw - mw - 8, Math.round(clientX - mw * 0.5)));
    var top = Math.max(8, Math.min(vh - mh - 8, Math.round(clientY - mh - 6)));
    menuEl.style.left = left + 'px';
    menuEl.style.top = top + 'px';
    reportHitboxes(true);
  }

  function clampRect(l, t, r, b, vw, vh) {
    var cl = Math.max(0, Math.round(l));
    var ct = Math.max(0, Math.round(t));
    var cr = Math.min(vw, Math.round(r));
    var cb = Math.min(vh, Math.round(b));
    if (cr <= cl || cb <= ct) return null;
    return [cl, ct, cr, cb];
  }

  function updateMoveBounds(info) {
    if (!info) return;
    if (moveCoordsEl && typeof info.x === 'number' && typeof info.y === 'number') {
      var wText = info.fullWidth ? '全宽' : String(info.width);
      var hText = (typeof info.height === 'number' && info.height > 0) ? ('×' + info.height) : '';
      moveCoordsEl.textContent = info.x + ', ' + info.y + ' · ' + wText + hText;
    }
    if (moveBarEl) {
      var widthBtns = moveBarEl.querySelectorAll('button[data-width]');
      for (var i = 0; i < widthBtns.length; i++) {
        var bw = Number(widthBtns[i].getAttribute('data-width'));
        var active = info.fullWidth ? (bw === 0) : (Math.abs((info.width || 0) - bw) <= 8);
        widthBtns[i].setAttribute('aria-pressed', active ? 'true' : 'false');
      }
    }
  }

  function setMoveModeUi(enabled, info) {
    moveMode = !!enabled;
    if (document.body && document.body.classList) {
      if (moveMode) document.body.classList.add('is-move-mode');
      else document.body.classList.remove('is-move-mode');
    }
    if (moveBarEl) moveBarEl.hidden = !moveMode;
    if (moveGuideEl) moveGuideEl.hidden = !moveMode;
    if (info) updateMoveBounds(info);
    reportHitboxes(true);
  }

  function collectHitboxes() {
    var vw = Math.max(1, window.innerWidth || 1);
    var vh = Math.max(1, window.innerHeight || 1);
    var rects = [];
    var dragging = false;
    var airborne = false;

    var actors = stageEl ? stageEl.querySelectorAll('.ag-v2-mascot-actor') : [];
    for (var i = 0; i < actors.length; i++) {
      var el = actors[i];
      if (el.getAttribute('data-dragging') === '1') dragging = true;
      if (el.getAttribute('data-direct') === '1') airborne = true;
      var r = el.getBoundingClientRect();
      if (!r || r.width <= 0 || r.height <= 0) continue;
      // Generous padding so hats, hearts, sparks, and drop shadows are never clipped by SetWindowRgn
      var box = clampRect(r.left - 10, r.top - 20, r.right + 10, r.bottom + 6, vw, vh);
      if (box) rects.push(box);
    }

    var minis = stageEl ? stageEl.querySelectorAll('.ag-v2-mini-crab-canvas') : [];
    for (var j = 0; j < minis.length; j++) {
      var mel = minis[j];
      if (mel.getAttribute('data-dragging') === '1') dragging = true;
      if (mel.getAttribute('data-direct') === '1') airborne = true;
      var mr = mel.getBoundingClientRect();
      if (!mr || mr.width <= 0 || mr.height <= 0) continue;
      var mbox = clampRect(mr.left - 6, mr.top - 10, mr.right + 6, mr.bottom + 4, vw, vh);
      if (mbox) rects.push(mbox);
    }

    var hab = stageEl ? stageEl.querySelector('.ag-v2-habitat-prop') : null;
    if (hab) {
      var hr = hab.getBoundingClientRect();
      if (hr && hr.width > 0 && hr.height > 0) {
        // Generous padding for warm/prism radial glow around habitat prop
        var hbox = clampRect(hr.left - 28, hr.top - 28, hr.right + 28, hr.bottom + 10, vw, vh);
        if (hbox) rects.push(hbox);
      }
    }

    if (menuEl && !menuEl.hidden) {
      var cr = menuEl.getBoundingClientRect();
      if (cr && cr.width > 0 && cr.height > 0) {
        var cbox = clampRect(cr.left, cr.top, cr.right, cr.bottom, vw, vh);
        if (cbox) rects.push(cbox);
      }
    }

    if (signEl && !signEl.hidden) {
      var sr = signEl.getBoundingClientRect();
      if (sr && sr.width > 0 && sr.height > 0) {
        var sbox = clampRect(sr.left - 4, sr.top - 4, sr.right + 4, sr.bottom + 4, vw, vh);
        if (sbox) rects.push(sbox);
      }
    }

    if (pillEl && !pillEl.hidden) {
      var pr = pillEl.getBoundingClientRect();
      if (pr && pr.width > 0 && pr.height > 0) {
        var pbox = clampRect(pr.left - 4, pr.top - 4, pr.right + 4, pr.bottom + 4, vw, vh);
        if (pbox) rects.push(pbox);
      }
    }

    if (isDraggingNow) dragging = true;
    if (Date.now() - lastPetReleaseAt < 650) airborne = true;

    return {
      type: 'hitboxes',
      vw: vw,
      vh: vh,
      dragging: dragging,
      airborne: airborne,
      modalOpen: modalOpen,
      rects: rects,
    };
  }

  function reportHitboxes(force) {
    var payload = collectHitboxes();
    var sig = JSON.stringify(payload);
    if (!force && sig === lastHitSig) return payload;
    lastHitSig = sig;
    postHost(payload);
    return payload;
  }

  function onHostMessage(ev) {
    var msg = ev && ev.data;
    if (!msg) return;
    if (typeof msg === 'string') {
      try { msg = JSON.parse(msg); } catch (e) { return; }
    }
    if (!msg || typeof msg !== 'object') return;

    if (msg.type === 'bridgeReply' && msg.id && pendingBridgeCalls[msg.id]) {
      var cb = pendingBridgeCalls[msg.id];
      delete pendingBridgeCalls[msg.id];
      cb(msg.result);
      return;
    }
    if (msg.type === 'applyConfig') {
      applyConfig(msg.config || msg, false);
      return;
    }
    if (msg.type === 'demo') {
      runDemo(msg.cmd);
      return;
    }
    if (msg.type === 'openCodex') {
      openCodex();
      return;
    }
    if (msg.type === 'moveMode') {
      setMoveModeUi(!!msg.enabled, msg);
      return;
    }
    if (msg.type === 'boundsUpdated') {
      updateMoveBounds(msg);
      if (rig && typeof rig.syncViewportBounds === 'function') {
        rig.syncViewportBounds();
      }
      reportHitboxes(true);
      return;
    }
    if (msg.type === 'systemDoze') {
      if (rig && typeof rig.setSystemDoze === 'function') {
        rig.setSystemDoze(!!msg.active, msg.mode || 'afk');
      }
      reportHitboxes(true);
      return;
    }
    if (msg.type === 'userType') {
      if (rig && typeof rig.onUserType === 'function') {
        if (msg.signal === '?') rig.onUserType('?');
        else if (msg.signal === '!') rig.onUserType('!');
        else rig.onUserType('a');
      }
      return;
    }
    if (msg.type === 'hostVisibility') {
      if (rig) {
        if (msg.hidden && typeof rig.park === 'function') rig.park(true);
        else if (!msg.hidden && typeof rig.resume === 'function') rig.resume();
      }
      return;
    }
    if (msg.type === 'audioBeat') {
      if (rig && typeof rig.onAudioBeat === 'function') {
        rig.onAudioBeat(Number(msg.intensity) || 0.5);
      }
      return;
    }
    if (msg.type === 'powerEvent') {
      var pct = typeof msg.percent === 'number' ? msg.percent : 0;
      if (msg.kind === 'pluggedIn') {
        if (rig && typeof rig.triggerPowerCue === 'function') rig.triggerPowerCue('pluggedIn');
        if (pillMode !== 'breakPrompt' && pillMode !== 'resting') {
          showPetPill('power', '已接通电源 · ' + pct + '%', [], 3000);
        }
      } else if (msg.kind === 'lowBattery') {
        if (rig && typeof rig.triggerPowerCue === 'function') rig.triggerPowerCue('lowBattery');
        if (pillMode !== 'breakPrompt' && pillMode !== 'resting') {
          showPetPill('power', '电量 ' + pct + '% · 该充电啦', [
            { label: '知道了', primary: false, onClick: function () { hidePetPill(); } },
          ], 8000);
        }
      }
      return;
    }
    if (msg.type === 'companion') {
      if (msg.kind === 'breakRemind') {
        var mins = Number(msg.minutes) || 25;
        if (rig && typeof rig.triggerBreakCue === 'function') rig.triggerBreakCue('remind');
        showPetPill('breakPrompt', '已专注 ' + mins + ' 分钟 · 喝口水伸个懒腰', [
          {
            label: '休息 5 分钟',
            primary: true,
            onClick: function () { startRestCountdown(); },
          },
          {
            label: '知道了',
            primary: false,
            onClick: function () {
              hidePetPill();
              postHost({ type: 'breakAck', startRest: false });
            },
          },
        ], 0);
      } else if (msg.kind === 'breakReset') {
        hidePetPill();
      }
      return;
    }
  }

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener('message', onHostMessage);
  }
  window.__prismPetsHostMessage = function (msg) {
    onHostMessage({ data: msg });
  };

  // Shift+right-click on pet or right-click on habitat prop opens quick menu
  document.addEventListener('contextmenu', function (ev) {
    var target = ev.target;
    if (!target || !target.closest) return;
    var isHab = !!target.closest('.ag-v2-habitat-prop');
    var isPet = !!target.closest('.ag-v2-mascot-actor, .ag-v2-mini-crab-canvas');
    if (isHab || (isPet && ev.shiftKey)) {
      ev.preventDefault();
      ev.stopPropagation();
      isDraggingNow = false;
      petPointer = null;
      openCtxMenu(ev.clientX, ev.clientY);
      return;
    }
    if (!target.closest('#pet-ctx-menu')) {
      closeCtxMenu();
      ev.preventDefault();
    }
  }, true);

  document.addEventListener('pointerdown', function (ev) {
    var target = ev.target;
    if (target && target.closest && !target.closest('#pet-ctx-menu')) {
      closeCtxMenu();
    }
    var petEl = target && target.closest ? target.closest('.ag-v2-mascot-actor, .ag-v2-mini-crab-canvas') : null;
    if (petEl) {
      if (ev.button === 0) {
        isDraggingNow = true;
        if (currentCfg.clickSound !== false) ensureAudioCtx();
        petPointer = {
          x: ev.clientX,
          y: ev.clientY,
          t: Date.now(),
          isMini: !!target.closest('.ag-v2-mini-crab-canvas'),
          preStack: countTowerMembers(),
        };
      }
      if (pillMode === 'breakPrompt') {
        hidePetPill();
        postHost({ type: 'breakAck', startRest: false });
      }
    }
    reportHitboxes(true);
  }, true);

  document.addEventListener('pointerup', function (ev) {
    if (isDraggingNow) {
      lastPetReleaseAt = Date.now();
    }
    if (petPointer) {
      var info = petPointer;
      petPointer = null;
      var dx = ev.clientX - info.x;
      var dy = ev.clientY - info.y;
      var dist = Math.sqrt(dx * dx + dy * dy);
      if (dist >= 10) {
        setTimeout(function () {
          var after = countTowerMembers();
          if (after > info.preStack) playPetSound('stack', after);
          else playPetSound('drop');
        }, 40);
      }
    }
    isDraggingNow = false;
    setTimeout(function () { reportHitboxes(true); }, 16);
  }, true);

  document.addEventListener('pointercancel', function () {
    isDraggingNow = false;
    petPointer = null;
    reportHitboxes(true);
  }, true);

  window.addEventListener('blur', function () {
    if (isDraggingNow || petPointer) {
      isDraggingNow = false;
      petPointer = null;
      reportHitboxes(true);
    }
  });

  document.addEventListener('keydown', function (ev) {
    if (ev.key === 'Escape') {
      if (menuEl && !menuEl.hidden) {
        closeCtxMenu();
      } else if (moveMode) {
        postHost({ type: 'setMoveMode', enabled: false });
      }
    }
  });

  if (moveGripEl) {
    moveGripEl.addEventListener('pointerdown', function (ev) {
      if (ev.button !== 0) return;
      ev.preventDefault();
      ev.stopPropagation();
      postHost({ type: 'startWindowDrag' });
    });
  }

  if (moveDoneBtn) {
    moveDoneBtn.addEventListener('click', function () {
      postHost({ type: 'setMoveMode', enabled: false });
    });
  }

  if (signEl) {
    signEl.addEventListener('click', function (ev) {
      ev.stopPropagation();
      if (!currentCfg.focusSignPinned) {
        if (signHideTimer) { clearTimeout(signHideTimer); signHideTimer = 0; }
        signEl.hidden = true;
        updateOverlayPositions();
        reportHitboxes(true);
      }
    });
    signEl.addEventListener('dblclick', function (ev) {
      ev.stopPropagation();
      postHost({ type: 'editFocusSign' });
    });
  }

  if (moveBarEl) {
    moveBarEl.addEventListener('click', function (ev) {
      var btn = ev.target && ev.target.closest ? ev.target.closest('button') : null;
      if (!btn) return;
      if (btn.hasAttribute('data-width')) {
        postHost({ type: 'setWindowWidth', width: Number(btn.getAttribute('data-width')) || 0 });
      } else if (btn.hasAttribute('data-snap')) {
        postHost({ type: 'snapPosition', preset: btn.getAttribute('data-snap') });
      }
    });
  }

  window.addEventListener('resize', function () {
    if (rig && typeof rig.syncViewportBounds === 'function') {
      rig.syncViewportBounds();
    }
    reportHitboxes(true);
  });

  function boot() {
    applyThemeAttr(currentCfg.theme);

    if (window.__agPrismMascotBond && typeof window.__agPrismMascotBond.hydrateFromDisk === 'function') {
      try {
        window.__agPrismMascotBond.hydrateFromDisk(window, { force: true });
      } catch (e) {}
    }

    var rigApi = window.__agDualMascotRig;
    if (!rigApi || typeof rigApi.mountDualMascotStage !== 'function') {
      postHost({ type: 'error', message: 'dual-mascot-rig.js failed to load' });
      return;
    }

    rig = rigApi.mountDualMascotStage(stageEl, {
      alwaysActive: true,
      autoDoze: currentCfg.autoDoze !== false,
      slashAutoRotate: currentCfg.slashAutoRotate !== false,
      camp: currentCfg.camp,
      mascot: currentCfg.mascot,
      winter: !!currentCfg.winter,
      streaming: !!currentCfg.streaming,
      reducedMotion: false,
      popoverRightWidth: 0,
      leftReserveWidth: 0,
      rightReserveWidth: 0,
    });
    window.__prismPetsRig = rig;

    if (typeof MutationObserver === 'function' && document.body) {
      modalObserver = new MutationObserver(function () {
        checkModalState();
      });
      modalObserver.observe(document.body, { childList: true, subtree: false });
    }

    // Immediate and periodic hitbox synchronization (~15 Hz, only posts on change)
    var hb = reportHitboxes(true);
    hitTimer = setInterval(function () {
      checkModalState();
      updateOverlayPositions();
      reportHitboxes(false);
    }, 66);

    if (!readySent) {
      readySent = true;
      var snap = rig && rig.getLayoutSnapshot ? rig.getLayoutSnapshot() : null;
      var actorIds = snap && Array.isArray(snap.actors) ? snap.actors.map(function (a) { return a.id; }) : [];
      postHost({
        type: 'ready',
        actors: actorIds,
        rectCount: hb.rects.length,
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot, { once: true });
  } else {
    boot();
  }

  window.addEventListener('beforeunload', function () {
    clearSignTimers();
    clearPillTimers();
    if (hitTimer) clearInterval(hitTimer);
    if (modalObserver) modalObserver.disconnect();
    if (rig && typeof rig.dispose === 'function') rig.dispose();
  });
})();
