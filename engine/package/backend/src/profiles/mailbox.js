function n(){const t=new Map;return{send(e,s){t.has(e)||t.set(e,[]),t.get(e).push(s)},take(e){const s=t.get(e)??[];return t.delete(e),s}}}export{n as createMailbox};
