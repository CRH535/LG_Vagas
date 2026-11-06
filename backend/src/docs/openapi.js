import { parse as parseYaml } from 'yaml';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const dirname = path.dirname(fileURLToPath(import.meta.url));

const catalog = [
  ['GET','/health','Health',false],
  ['POST','/auth/register','Auth',false],['POST','/auth/login','Auth',false],['POST','/auth/logout','Auth',true],['POST','/auth/forgot-password','Auth',false],['POST','/auth/reset-password','Auth',false],['POST','/auth/refresh','Auth',false],['GET','/auth/me','Auth',true],
  ['GET','/profiles/me','Profiles',true],['PATCH','/profiles/me','Profiles',true],['POST','/profiles/me/avatar','Profiles',true],['POST','/profiles/me/cover','Profiles',true],['GET','/profiles/{id}','Profiles',false],['GET','/profiles/{id}/portfolio','Profiles',false],['POST','/profiles/me/portfolio','Profiles',true],['PATCH','/profiles/me/portfolio/{itemId}','Profiles',true],['DELETE','/profiles/me/portfolio/{itemId}','Profiles',true],['GET','/profiles/{id}/reviews','Reviews',false],
  ['POST','/access-requests','Access',true],['GET','/access-requests/me','Access',true],
  ['POST','/companies','Companies',true],['GET','/companies/{id}','Companies',false],['PATCH','/companies/{id}','Companies',true],['DELETE','/companies/{id}','Companies',true],['GET','/companies/me','Companies',true],
  ['GET','/jobs','Jobs',false],['GET','/jobs/{id}','Jobs',false],['POST','/jobs','Jobs',true],['PATCH','/jobs/{id}','Jobs',true],['DELETE','/jobs/{id}','Jobs',true],['PATCH','/jobs/{id}/status','Jobs',true],['POST','/jobs/{id}/save','Jobs',true],['DELETE','/jobs/{id}/save','Jobs',true],['GET','/jobs/saved/me','Jobs',true],['GET','/jobs/mine','Jobs',true],
  ['POST','/jobs/{jobId}/applications','Applications',true],['GET','/applications/me','Applications',true],['GET','/applications/{id}','Applications',true],['PATCH','/applications/{id}/cancel','Applications',true],['GET','/jobs/{jobId}/applications','Applications',true],['PATCH','/applications/{id}/status','Applications',true],['GET','/applications/{id}/history','Applications',true],['GET','/applications/{id}/resume-url','Applications',true],
  ['GET','/services','Services',false],['GET','/services/{id}','Services',false],['POST','/services','Services',true],['PATCH','/services/{id}','Services',true],['DELETE','/services/{id}','Services',true],['PATCH','/services/{id}/status','Services',true],['POST','/services/{id}/media','Services',true],['DELETE','/services/{id}/media/{mediaId}','Services',true],['GET','/services/mine','Services',true],
  ['POST','/services/{serviceId}/requests','Services',true],['GET','/service-requests/me','Services',true],['GET','/service-requests/{id}','Services',true],['PATCH','/service-requests/{id}/status','Services',true],
  ['POST','/service-requests/{requestId}/review','Reviews',true],['PATCH','/reviews/{id}','Reviews',true],['DELETE','/reviews/{id}','Reviews',true],
  ['POST','/conversations','Messages',true],['GET','/conversations','Messages',true],['GET','/conversations/{id}/messages','Messages',true],['POST','/conversations/{id}/messages','Messages',true],['PATCH','/conversations/{id}/read','Messages',true],
  ['GET','/notifications','Notifications',true],['PATCH','/notifications/{id}/read','Notifications',true],['PATCH','/notifications/read-all','Notifications',true],['GET','/notifications/unread-count','Notifications',true],
  ['GET','/preferences','Preferences',true],['PATCH','/preferences','Preferences',true],['PATCH','/preferences/notifications','Preferences',true],['PATCH','/preferences/privacy','Preferences',true],['GET','/search','Search',false],
  ['GET','/admin/dashboard','Admin',true],['GET','/admin/users','Admin',true],['GET','/admin/users/{id}','Admin',true],['PATCH','/admin/users/{id}/block','Admin',true],['PATCH','/admin/users/{id}/unblock','Admin',true],['GET','/admin/access-requests','Admin',true],['PATCH','/admin/access-requests/{id}/approve','Admin',true],['PATCH','/admin/access-requests/{id}/reject','Admin',true],['PATCH','/admin/access-requests/{id}/revoke','Admin',true],['GET','/admin/jobs','Admin',true],['PATCH','/admin/jobs/{id}/moderate','Admin',true],['GET','/admin/services','Admin',true],['PATCH','/admin/services/{id}/moderate','Admin',true],['GET','/admin/audit-logs','Admin',true]
];

export function loadOpenApi() {
  const document=parseYaml(readFileSync(path.join(dirname,'openapi.yaml'),'utf8'));
  for(const [method,route,tag,secured] of catalog){
    document.paths[route]??={};
    const key=method.toLowerCase();
    if(document.paths[route][key]){continue;}
    const parameters=[...route.matchAll(/\{(\w+)\}/g)].map((match)=>({name:match[1],in:'path',required:true,schema:{type:'string',format:'uuid'}}));
    const status=method==='POST'?'201':method==='DELETE'?'204':'200';
    document.paths[route][key]={tags:[tag],summary:`${method} ${route}`,security:secured?[{bearerAuth:[]}]:[],parameters,responses:{[status]:{description:'Operação realizada'},'400':{$ref:'#/components/responses/Error'},'401':{$ref:'#/components/responses/Error'},'403':{$ref:'#/components/responses/Error'}}};
  }
  return document;
}

export const documentedRouteCount=catalog.length;
