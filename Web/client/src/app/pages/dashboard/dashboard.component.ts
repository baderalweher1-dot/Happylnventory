import { Component, OnDestroy, OnInit } from '@angular/core';
import { AuthService } from '../../_guards/auth.service';
import { DashboardService } from './dashboard.service';
import { ActivatedRoute, Router } from '@angular/router';
import { DatePipe } from '@angular/common';
import { ChartOptions, ChartData } from 'chart.js';
import { ItemsService } from '../items/items.service';
import { UsersService } from '../users/users.service';
import { WarehouseService } from '../warehouse/warehouse.service';

/**
 * A single KPI tile. `value` stays null when the metric could not be loaded,
 * so the template renders an em dash rather than a misleading zero.
 */
export interface KpiState {
  value: number | null;
  caption: string;
  loading: boolean;
}

/** Page size of 1: the API computes the full Count before paging. */
const COUNT_FILTER = () => ({ keyword: '', pageIndex: 0, pageSize: 1 });

@Component({
  selector: 'app-dashboard',
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss']
})
export class DashboardComponent implements OnInit, OnDestroy {
  barChartData: ChartData<'bar'> = {
    labels: [],
    datasets: []
  };

  totalItems: KpiState = { value: null, caption: 'Active item records', loading: true };
  totalWarehouses: KpiState = { value: null, caption: 'Active warehouses', loading: true };
  totalUsers: KpiState = { value: null, caption: 'Active user accounts', loading: true };
  lowestStock: KpiState = { value: null, caption: '', loading: true };

  /** Sorted copies, built once per response (not getters -- no re-sorting per CD cycle). */
  highItems: ItemQuantityDto[] = [];
  lowItems: ItemQuantityDto[] = [];

  chartLoading = true;
  highItemsLoading = true;
  lowItemsLoading = true;

  constructor(
    public authService: AuthService,
    public dashboardService: DashboardService,
    public route: ActivatedRoute,
    public datePipe: DatePipe,
    private router: Router,
    private itemsService: ItemsService,
    private usersService: UsersService,
    private warehouseService: WarehouseService
  ) {
    this.dashboardService.GetWarehouseStatus().then((status: any) => {
      if (status) {
        this.dashboardService.warehouseStatus = status;
        this.barChartData = {
          labels: this.dashboardService.warehouseStatus.map(item => item.warehouseName),
          datasets: [
            {
              // The API returns Warehouse.Items.Count() -- a count of item
              // records per warehouse, NOT a sum of stock quantities.
              data: this.dashboardService.warehouseStatus.map(item => item.inventoryCount),
              label: 'Item records',
              backgroundColor: '#05c68d',
              hoverBackgroundColor: '#04a877',
              borderRadius: 6,
              maxBarThickness: 56
            }
          ]
        };
      }
      this.chartLoading = false;
    });

    this.dashboardService.GetTopHighItems().then((items: any) => {
      if (items) {
        this.dashboardService.topHighItems = items;
        this.highItems = [...this.dashboardService.topHighItems].sort((a, b) => b.quantity - a.quantity);
      }
      this.highItemsLoading = false;
    });

    this.dashboardService.GetTopLowItems().then((items: any) => {
      if (items) {
        this.dashboardService.topLowItems = items;
        this.lowItems = [...this.dashboardService.topLowItems].sort((a, b) => a.quantity - b.quantity);
      }
      this.setLowestStock();
      this.lowItemsLoading = false;
    });

    this.loadCounts();
  }

  ngOnInit(): void {
    console.log("Dashboard initialized");
  }

  ngOnDestroy(): void {
    console.log("Dashboard destroyed");
  }

  /** Totals come from the existing list endpoints, which return a full Count. */
  private loadCounts(): void {
    this.itemsService.GetAllItems(COUNT_FILTER()).then((response: any) => {
      this.totalItems.value = this.readCount(response);
      this.totalItems.loading = false;
    });

    this.warehouseService.GetAllWarehouses(COUNT_FILTER()).then((response: any) => {
      this.totalWarehouses.value = this.readCount(response);
      this.totalWarehouses.loading = false;
    });

    this.usersService.GetAllUsers(COUNT_FILTER()).then((response: any) => {
      this.totalUsers.value = this.readCount(response);
      this.totalUsers.loading = false;
    });
  }

  /** null (-> em dash) unless the response carried a real numeric count. */
  private readCount(response: any): number | null {
    return response && typeof response.count === 'number' ? response.count : null;
  }

  /** Smallest quantity in the already-fetched lowest-stock list. */
  private setLowestStock(): void {
    if (this.lowItems.length) {
      const lowest = this.lowItems[0];
      this.lowestStock.value = lowest.quantity;
      this.lowestStock.caption = lowest.itemName;
    }
    this.lowestStock.loading = false;
  }

  barChartOptions: ChartOptions<'bar'> = {
    responsive: true,
    maintainAspectRatio: false,
    plugins: {
      legend: {
        display: false
      },
      tooltip: {
        backgroundColor: '#0b1f3a',
        padding: 10,
        cornerRadius: 8,
        titleFont: { family: 'Roboto' },
        bodyFont: { family: 'Roboto' }
      }
    },
    scales: {
      x: {
        grid: { display: false },
        ticks: { color: '#64748b', font: { family: 'Roboto' } }
      },
      y: {
        beginAtZero: true,
        grid: { color: '#e2e8f0' },
        ticks: { color: '#64748b', font: { family: 'Roboto' }, precision: 0 }
      }
    }
  };

  // Literal type (not the wider ChartType) so it matches ChartOptions<'bar'>.
  barChartType: 'bar' = 'bar';

}
export interface WarehouseStatusDto {
  warehouseName: string;
  inventoryCount: number;
}

export interface ItemQuantityDto {
  itemName: string;
  quantity: number;
}
