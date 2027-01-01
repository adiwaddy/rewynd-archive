import e from"express";function a(){const t=e.Router();return t.post("/datarouter/api/v1/public/data",(o,r)=>{r.status(204).end()}),t}export{a as datarouterRoutes};
