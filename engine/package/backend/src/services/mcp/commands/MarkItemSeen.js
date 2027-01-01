function s({req:i,profile:e,tracker:m}){for(const t of i.body?.itemIds??[])e.items[t]&&e.items[t].attributes.item_seen!==1&&m.setItemAttribute(t,"item_seen",1)}export{s as markItemSeen};
