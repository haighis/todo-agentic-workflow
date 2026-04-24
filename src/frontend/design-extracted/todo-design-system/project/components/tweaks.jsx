// tweaks.jsx — floating Tweaks panel; wires to host via postMessage

function TweaksPanel({ state, setState }) {
  const [open, setOpen] = React.useState(false);

  React.useEffect(() => {
    const onMsg = (e) => {
      if (e.data?.type === '__activate_edit_mode') setOpen(true);
      if (e.data?.type === '__deactivate_edit_mode') setOpen(false);
    };
    window.addEventListener('message', onMsg);
    window.parent.postMessage({type: '__edit_mode_available'}, '*');
    return () => window.removeEventListener('message', onMsg);
  }, []);

  const setKey = (k, v) => {
    setState(s => ({...s, [k]: v}));
    window.parent.postMessage({type: '__edit_mode_set_keys', edits: {[k]: v}}, '*');
  };

  if (!open) return null;

  return (
    <div className="tweaks open">
      <div className="tweaks-h">
        <span className="tweaks-h-title">Tweaks</span>
        <button className="icon-btn" onClick={() => setOpen(false)}><IconX size={16}/></button>
      </div>

      <div className="tweaks-row">
        <div className="tweaks-label">Accent</div>
        <div className="tweaks-swatches">
          {[
            ['violet', 'oklch(48% 0.090 310)'],
            ['clay',   'oklch(55% 0.105 40)'],
            ['moss',   'oklch(48% 0.065 140)'],
            ['wheat',  'oklch(58% 0.090 80)'],
          ].map(([k, c]) => (
            <button key={k}
              className={"tweaks-sw " + (state.accent === k ? 'active' : '')}
              style={{background: c}}
              onClick={() => setKey('accent', k)}
              aria-label={k}/>
          ))}
        </div>
      </div>

      <div className="tweaks-row">
        <div className="tweaks-label">Agent personality</div>
        <div className="tweaks-opts">
          {[['journaler','Journaler'],['collaborator','Collaborator'],['librarian','Librarian']].map(([k,l]) => (
            <button key={k} className={"tweaks-opt " + (state.personality === k ? 'active' : '')} onClick={() => setKey('personality', k)}>{l}</button>
          ))}
        </div>
      </div>

      <div className="tweaks-row">
        <div className="tweaks-label">Bubble style</div>
        <div className="tweaks-opts">
          {[['editorial','Editorial'],['card','Card'],['minimal','Minimal']].map(([k,l]) => (
            <button key={k} className={"tweaks-opt " + (state.bubble === k ? 'active' : '')} onClick={() => setKey('bubble', k)}>{l}</button>
          ))}
        </div>
      </div>

      <div className="tweaks-row">
        <div className="tweaks-label">State</div>
        <div className="tweaks-opts">
          {[['full','Full'],['empty','Empty']].map(([k,l]) => (
            <button key={k} className={"tweaks-opt " + (state.mode === k ? 'active' : '')} onClick={() => setKey('mode', k)}>{l}</button>
          ))}
        </div>
      </div>
    </div>
  );
}

Object.assign(window, { TweaksPanel });
