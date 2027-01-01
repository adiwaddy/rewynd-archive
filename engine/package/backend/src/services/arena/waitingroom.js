import r from"express";function n(){const o=r.Router();return o.get("/waitingroom/api/waitingroom",(e,t)=>{t.status(204).end()}),o}export{n as waitingRoomRoutes};
