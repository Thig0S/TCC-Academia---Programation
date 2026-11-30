import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { map, Observable } from 'rxjs';
import { mapearSessaoApi, SessaoApiLeitura } from './contratos-api';

@Injectable({ providedIn: 'root' })
export class SessaoHttp {
  private readonly http = inject(HttpClient);

  consultar(): Observable<SessaoApiLeitura> {
    return this.http.get<unknown>('/api/v1/sessao').pipe(map(mapearSessaoApi));
  }
}
