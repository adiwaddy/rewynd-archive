import{createOutpost as o}from"../../../profiles/outposts.js";function p({req:t,session:e}){o(e,t.params.accountId,t.body?.templateId)}export{p as createOrUpgradeOutpostItem};
