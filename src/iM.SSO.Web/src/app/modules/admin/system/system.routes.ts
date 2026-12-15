import { Routes } from '@angular/router'
import { AdminsListComponent } from './admins/pages/admins-list.component'
import { ClientsListComponent } from './clients/pages/clients-list.component'
import { RolesListComponent } from './roles/pages/roles-list.component'

export default [
  { path: 'admins', component: AdminsListComponent },
  // Search hits link to '/admins/<id>' and '/roles/<id>'; the lists open records in a dialog.
  { path: 'admins/:id', redirectTo: 'admins' },
  { path: 'roles', component: RolesListComponent },
  { path: 'roles/:id', redirectTo: 'roles' },
  { path: 'clients', component: ClientsListComponent },
  { path: 'clients/:id', redirectTo: 'clients' },
] satisfies Routes
